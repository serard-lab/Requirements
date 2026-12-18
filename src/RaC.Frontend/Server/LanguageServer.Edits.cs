using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using RaC.Frontend.Edits;

namespace RaC.Frontend.Server;

public sealed partial class LanguageServer
{
    // The texts that an edit left, by the key of its inverse: while they are unchanged, undo gives back the exact text it replaced.
    private readonly Dictionary<string, Memo> memos = new(StringComparer.Ordinal);

    private sealed record Memo(EditOperation Forward, IReadOnlyList<(string Path, string Before, string After)> Files);

    private static string KeyOf(EditOperation operation) => JsonSerializer.Serialize(operation, JsonRpc.Json);

    // { operation, version }: the operation and the graph version that the diagram computed it on. Returns { edit, inverse,
    // id, ids } or { refusal }. The editor applies the edit and the next didChange makes it part of the graph.
    private async Task<object?> EditAsync(JsonNode? parameters, CancellationToken cancel)
    {
        var operation = parameters?["operation"].Deserialize<EditOperation>(JsonRpc.Json)
            ?? throw new RpcException(RpcException.InvalidParams, "rac/edit needs an operation.");
        var expected = parameters?["version"]?.GetValue<int>();
        await loading;
        var read = false;
        object result;
        await gate.WaitAsync(cancel);
        try
        {
            if (workspace == null || model == null || state != "ready") return new { refusal = "RaC has not read the workspace yet." };
            read = await CurrentAsync(cancel);
            if (expected is { } seen && seen != version)
                throw new RpcException(RpcException.ContentModified, "The sources changed since the diagram was drawn. It is drawn again: try once more.");
            result = await EditOrUndoAsync(operation, cancel);
        }
        finally { gate.Release(); }
        if (read) await PublishAsync();
        return result;
    }

    // Reads again when the editor changed a file since the last read, so that symbols and text agree.
    private async Task<bool> CurrentAsync(CancellationToken cancel)
    {
        if (workspace!.Solution == readSolution) return false;
        await ReadAsync(cancel);
        return true;
    }

    private async Task<object> EditOrUndoAsync(EditOperation operation, CancellationToken cancel)
    {
        var key = KeyOf(operation);
        if (memos.Remove(key, out var memo) && memo.Files.All(f => Text(f.Path) == f.After))
        {
            var restore = memo.Files.Select(f => (f.Path, Change: Difference(f.After, f.Before))).ToList();
            memos[KeyOf(memo.Forward)] = new(operation, memo.Files.Select(f => (f.Path, f.After, f.Before)).ToList());
            return new { edit = new { documentChanges = restore.Select(r => TextEdits(r.Path, SourceText.From(Text(r.Path)!), [r.Change])).ToArray() }, inverse = memo.Forward };
        }
        var result = await ConceptEdits.ApplyAsync(readSolution!, model!, operation, cancel);
        if (result.Refusal != null || result.Solution == null) return new { refusal = result.Refusal ?? "The edit was refused." };
        var (edit, files) = await WorkspaceEditAsync(readSolution!, result.Solution, cancel);
        // Renames are undone by renaming back: Roslyn gives back the same text.
        if (result.Inverse != null && operation.Operation != "rename") memos[KeyOf(result.Inverse)] = new(operation, files);
        return new { edit, inverse = result.Inverse, id = result.Id, ids = result.Ids };
    }

    private string? Text(string path) =>
        Documents(path).Select(id => workspace!.Solution.GetDocument(id)!.GetTextAsync().Result.ToString()).FirstOrDefault();

    // The single change that turns one text into another: what lies between their common start and their common end.
    private static TextChange Difference(string before, string after)
    {
        var start = 0;
        while (start < before.Length && start < after.Length && before[start] == after[start]) start++;
        var end = 0;
        while (end < before.Length - start && end < after.Length - start && before[^(end + 1)] == after[^(end + 1)]) end++;
        return new(TextSpan.FromBounds(start, before.Length - end), after[start..^end]);
    }

    private object TextEdits(string path, SourceText text, IEnumerable<TextChange> changes)
    {
        int? known;
        lock (open) known = open.TryGetValue(path, out var held) ? held.Version : null;
        return new
        {
            textDocument = new { uri = new Uri(path).AbsoluteUri, version = known },
            edits = changes.Select(change =>
            {
                var span = text.Lines.GetLinePositionSpan(change.Span);
                return new
                {
                    range = new { start = new { line = span.Start.Line, character = span.Start.Character }, end = new { line = span.End.Line, character = span.End.Character } },
                    newText = change.NewText ?? ""
                };
            }).ToArray()
        };
    }

    // An LSP WorkspaceEdit from the documents that differ between two solutions, with the files that a rename renames.
    private async Task<(object Edit, List<(string Path, string Before, string After)> Files)> WorkspaceEditAsync(Solution before, Solution after, CancellationToken cancel)
    {
        var edits = new List<object>();
        var renames = new List<object>();
        var files = new List<(string, string, string)>();
        var seen = new HashSet<string>(PathComparer);
        foreach (var project in after.GetChanges(before).GetProjectChanges())
            foreach (var id in project.GetChangedDocuments(onlyGetDocumentsWithTextChanges: false))
            {
                var old = before.GetDocument(id)!;
                var changed = after.GetDocument(id)!;
                if (old.FilePath is not { } path || !seen.Add(path)) continue;
                var text = await old.GetTextAsync(cancel);
                var changes = (await changed.GetTextChangesAsync(old, cancel)).ToList();
                if (changes.Count > 0)
                {
                    edits.Add(TextEdits(path, text, changes));
                    files.Add((path, text.ToString(), (await changed.GetTextAsync(cancel)).ToString()));
                }
                var renamed = changed.FilePath != null && !PathComparer.Equals(changed.FilePath, path) ? changed.FilePath
                    : changed.Name != old.Name ? Path.Combine(Path.GetDirectoryName(path)!, changed.Name) : null;
                if (renamed != null) renames.Add(new { kind = "rename", oldUri = new Uri(path).AbsoluteUri, newUri = new Uri(renamed).AbsoluteUri });
            }
        return (new { documentChanges = edits.Concat(renames).ToArray() }, files);
    }

    // Quick fixes on a concept's declaration: a feature that satisfies no requirement, a requirement that nothing verifies.
    private async Task<object?> CodeActionsAsync(JsonNode? parameters, CancellationToken cancel)
    {
        var file = Relative(PathOf(parameters!["textDocument"]!["uri"]!.GetValue<string>()));
        var line = parameters["range"]!["start"]!["line"]!.GetValue<int>();
        if (loading.IsCompleted == false || model == null) return Array.Empty<object>();
        var actions = new List<object>();
        var read = false;
        await gate.WaitAsync(cancel);
        try
        {
            if (workspace == null || state != "ready") return actions;
            read = await CurrentAsync(cancel);
            var graph = model.Graph;
            foreach (var site in model.Sites.Where(s => s.Declaration && s.File == file && s.Line == line).ToList())
            {
                var node = graph[site.Id];
                var spec = site.Id.Split(':')[0];
                var offers = new List<(string Title, EditOperation Operation)>();
                if (node.Kind == "feature" && !graph.Out(node.Id).Any(e => e.Relation == "satisfies"))
                    foreach (var requirement in graph.Out(spec).Where(e => e.Relation == "contains").Select(e => graph[e.To]).Where(n => n.Kind == "requirement"))
                        offers.Add(($"Declare ISatisfies<{requirement.Name}> on {node.Name}", EditOperation.Add(new(node.Id, "satisfies", requirement.Id))));
                if (node.Kind == "requirement" && !graph.In(node.Id).Any(e => e.Relation == "verifies"))
                    foreach (var feature in graph.In(node.Id).Where(e => e.Relation == "satisfies").Select(e => e.From))
                        foreach (var criterion in graph.In(feature).Where(e => e.Relation == "belongsTo").Select(e => e.From))
                            if (ConceptEdits.Owner(model, criterion) is { } owner)
                                offers.Add(($"Declare IVerifies<{node.Name}> on {owner.Name}", EditOperation.Add(new(criterion, "verifies", node.Id))));
                foreach (var (title, operation) in offers.Take(20))
                {
                    var result = await ConceptEdits.ApplyAsync(readSolution!, model, operation, cancel);
                    if (result.Solution == null) continue;
                    var (edit, _) = await WorkspaceEditAsync(readSolution!, result.Solution, cancel);
                    actions.Add(new { title, kind = "quickfix", edit });
                }
            }
        }
        finally { gate.Release(); }
        if (read) await PublishAsync();
        return actions;
    }
}
