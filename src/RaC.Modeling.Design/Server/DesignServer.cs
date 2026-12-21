using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using RaC.Frontend.Server;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Design.Server;

/// <summary>
/// rac design serve: the designs of a system workspace for an editor, derived again a moment after each change of its
/// SysML files, unsaved text included, as rac design derive derives them. It serves the views, the trace of each
/// requirement from the system to the code and the tests, and back, and edits as reviewed proposals: a rename, and a new
/// type or multiplicity of a feature. It writes no file, and the editor applies an edit that it accepted as one operation.
/// </summary>
public sealed partial class DesignServer
{
    private readonly JsonRpc rpc;
    private readonly TextWriter log;
    private readonly string manifest;
    private readonly string root;
    private readonly SemaphoreSlim gate = new(1, 1);
    // The text that the editor holds for each open file of the workspace, by path from the root, with LF line ends.
    private readonly Dictionary<string, string> open = new(StringComparer.Ordinal);
    private readonly HashSet<string> published = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Change> proposals = new(StringComparer.Ordinal);
    private readonly TaskCompletionSource<bool> exited = new();
    private readonly TaskCompletionSource<bool> first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private CancellationTokenSource? pending;
    private Snapshot? current;
    private int version;

    // What a derivation gave: the workspace, and the views of the last designs that nothing blocked.
    private sealed record Snapshot(int Version, DesignWorkspace? Workspace, string State, string? Message, IReadOnlyList<View> Views, bool Stale);

    /// <summary>A view of the designs, as Mermaid text, and as boxes and edges when it is drawn so.</summary>
    /// <param name="Name">The file of the view without .mmd, such as Orders.PaymentRetry.states.</param>
    /// <param name="Kind">components, classes, states or sequence.</param>
    /// <param name="Graph">The boxes and edges of the view, which a diagram lays out itself; null for a sequence.</param>
    public sealed record View(string Name, string Kind, string Text, ViewGraph? Graph = null);

    /// <summary>How long after the last change the designs are derived again.</summary>
    public TimeSpan Delay { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>The folder that holds the generated workspaces, such as Orders.CSharp: the root of the system workspace unless given.</summary>
    public string? Code { get; init; }

    /// <param name="manifest">The manifest of the system workspace, such as models/plans.yaml.</param>
    public DesignServer(Stream input, Stream output, TextWriter log, string manifest)
    {
        this.log = log;
        this.manifest = Path.GetFullPath(manifest);
        // The root of the workspace, as DesignWorkspace.Load finds it: the folder above the one of the manifest.
        var folder = Path.GetDirectoryName(this.manifest)!;
        root = Path.GetDirectoryName(folder) ?? folder;
        rpc = new JsonRpc(input, output, log);
        rpc.OnRequest("initialize", (_, _) => Task.FromResult<object?>(new
        {
            capabilities = new { textDocumentSync = new { openClose = true, change = 1 } },
            serverInfo = new { name = "rac design", version = typeof(DesignServer).Assembly.GetName().Version?.ToString() }
        }));
        rpc.OnNotification("initialized", (_, _) => { _ = Task.Run(() => DeriveAsync(CancellationToken.None)); return Task.CompletedTask; });
        rpc.OnRequest("shutdown", (_, _) => Task.FromResult<object?>(null));
        rpc.OnNotification("exit", (_, _) => { exited.TrySetResult(true); return Task.CompletedTask; });
        rpc.OnNotification("textDocument/didOpen", (parameters, _) => Changed(parameters?["textDocument"]?["uri"], parameters?["textDocument"]?["text"]?.GetValue<string>()));
        rpc.OnNotification("textDocument/didChange", (parameters, _) => Changed(parameters?["textDocument"]?["uri"], parameters?["contentChanges"]?.AsArray().LastOrDefault()?["text"]?.GetValue<string>()));
        rpc.OnNotification("textDocument/didClose", (parameters, _) => Changed(parameters?["textDocument"]?["uri"], null));
        rpc.OnNotification("workspace/didChangeWatchedFiles", (_, _) => { Schedule(); return Task.CompletedTask; });
        rpc.OnRequest("design/views", async (_, cancel) => Shown(await CurrentAsync(cancel)));
        rpc.OnRequest("design/trace", TraceAsync);
        rpc.OnRequest("design/at", AtAsync);
        rpc.OnRequest("design/locate", LocateAsync);
        rpc.OnRequest("design/rename", (parameters, cancel) => ProposeAsync(Kind.Rename, parameters, "name", cancel));
        rpc.OnRequest("design/retype", (parameters, cancel) => ProposeAsync(Kind.Retype, parameters, "type", cancel));
        rpc.OnRequest("design/multiplicity", (parameters, cancel) => ProposeAsync(Kind.Multiplicity, parameters, "multiplicity", cancel));
        rpc.OnRequest("design/confirm", ConfirmAsync);
    }

    /// <summary>Serves until the client sends exit or closes the input.</summary>
    public async Task RunAsync(CancellationToken cancel = default)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var reading = rpc.RunAsync(stop.Token);
        await Task.WhenAny(reading, exited.Task);
        stop.Cancel();
        try { await reading; } catch (OperationCanceledException) { }
    }

    // ---- Derivation ----

    private Task Changed(JsonNode? uri, string? text)
    {
        if (uri?.GetValue<string>() is not { } given || Relative(given) is not { } path || !IsInput(path)) return Task.CompletedTask;
        lock (open)
        {
            if (text == null) open.Remove(path);
            else open[path] = text.Replace("\r\n", "\n", StringComparison.Ordinal);
        }
        Schedule();
        return Task.CompletedTask;
    }

    // What a system workspace reads: its SysML files, its manifest and the refinement files of its plans.
    private static bool IsInput(string path) => path.EndsWith(".sysml", StringComparison.Ordinal) || path.EndsWith(".yaml", StringComparison.Ordinal) || path.EndsWith(Refinements.Suffix, StringComparison.Ordinal);

    // Derives again once the editor stops changing the files for a moment.
    private void Schedule()
    {
        var next = new CancellationTokenSource();
        Interlocked.Exchange(ref pending, next)?.Cancel();
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(Delay, next.Token);
                await DeriveAsync(next.Token);
            }
            catch (OperationCanceledException) { }
        });
    }

    private async Task DeriveAsync(CancellationToken cancel)
    {
        await gate.WaitAsync(cancel);
        Snapshot snapshot;
        try
        {
            cancel.ThrowIfCancellationRequested();
            Dictionary<string, string> texts;
            lock (open) texts = new(open, StringComparer.Ordinal);
            var clock = Stopwatch.StartNew();
            var number = ++version;
            try
            {
                var workspace = DesignWorkspace.Load(manifest, texts);
                var blocked = workspace.Designs == null || workspace.IsInvalid;
                snapshot = blocked
                    ? new(number, workspace, "invalid", "The designs cannot be derived: the diagnostics say why. The views are those of the last designs that could be.", current?.Views ?? [], true)
                    : new(number, workspace, "ready", null, Views(workspace.Designs!), false);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                snapshot = new(number, null, "failed", error.Message, current?.Views ?? [], true);
            }
            current = snapshot;
            log.WriteLine($"Derived v{number} in {clock.ElapsedMilliseconds} ms: {snapshot.State}, {snapshot.Views.Count} views.");
        }
        finally { gate.Release(); }
        first.TrySetResult(true);
        await PublishAsync(snapshot);
        await rpc.NotifyAsync("design/changed", Shown(snapshot));
    }

    private async Task<Snapshot> CurrentAsync(CancellationToken cancel)
    {
        await first.Task.WaitAsync(cancel);
        return current!;
    }

    /// <summary>The views of designs, as rac design derive writes them under .rac/models/views.</summary>
    public static IReadOnlyList<View> Views(DesignSet designs)
    {
        var graphs = DesignViews.Graphs(designs.Resources).ToDictionary(view => view.Name, view => view.Graph, StringComparer.Ordinal);
        return
        [
            .. DesignWorkspace.FilesOf(designs).Where(file => file.Path.StartsWith(DesignWorkspace.Cache + "/views/", StringComparison.Ordinal)).Select(file =>
            {
                var name = Path.GetFileNameWithoutExtension(file.Path);
                var kind = name == "components" ? "components" : name[(name.LastIndexOf('.') + 1)..];
                return new View(name, kind, file.Content, graphs.GetValueOrDefault(name));
            })
        ];
    }

    private object Shown(Snapshot snapshot) => new
    {
        version = snapshot.Version,
        state = snapshot.State,
        message = snapshot.Message,
        stale = snapshot.Stale,
        views = snapshot.Views,
        diagnostics = (snapshot.Workspace?.Diagnostics ?? []).Select(diagnostic => new
        {
            code = diagnostic.Code,
            severity = diagnostic.Severity.ToString().ToLowerInvariant(),
            message = diagnostic.Message,
            resolution = diagnostic.Resolution,
            location = diagnostic.Location == null ? null : Located(snapshot, diagnostic.Location)
        })
    };

    // The diagnostics of each file as the editor shows them, and none for a file that has none any more.
    private async Task PublishAsync(Snapshot snapshot)
    {
        var files = (snapshot.Workspace?.Diagnostics ?? []).Where(diagnostic => diagnostic.Location != null)
            .Select(diagnostic => (Diagnostic: diagnostic, Place: Place(diagnostic.Location!))).Where(pair => pair.Place != null)
            .GroupBy(pair => pair.Place!.Value.Path, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        foreach (var path in published.Except(files.Keys).ToArray())
        {
            await rpc.NotifyAsync("textDocument/publishDiagnostics", new { uri = UriOf(path), diagnostics = Array.Empty<object>() });
            published.Remove(path);
        }
        foreach (var (path, found) in files)
        {
            await rpc.NotifyAsync("textDocument/publishDiagnostics", new
            {
                uri = UriOf(path),
                version = (int?)null,
                diagnostics = found.Select(pair => new
                {
                    range = Range(snapshot, path, pair.Place!.Value.Line, pair.Place!.Value.Column),
                    severity = pair.Diagnostic.Severity switch { DiagnosticSeverity.Error => 1, DiagnosticSeverity.Warning => 2, _ => 3 },
                    code = pair.Diagnostic.Code,
                    source = "rac design",
                    message = pair.Diagnostic.Resolution == null ? pair.Diagnostic.Message : $"{pair.Diagnostic.Message} {pair.Diagnostic.Resolution}"
                })
            });
            published.Add(path);
        }
    }

    // ---- Trace ----

    private async Task<object?> TraceAsync(JsonNode? parameters, CancellationToken cancel)
    {
        var id = parameters?["id"]?.GetValue<string>() ?? throw new RpcException(RpcException.InvalidParams, "Give the ID of a requirement or of a verification case.");
        var snapshot = await CurrentAsync(cancel);
        var designs = snapshot.Workspace?.Designs ?? throw new RpcException(RpcException.RequestFailed, snapshot.Message ?? "The system cannot be read.");
        var requirement = designs.Requirements.FirstOrDefault(requirement => requirement.Id == id)
            ?? designs.Requirements.FirstOrDefault(requirement => requirement.Verifications.Any(verification => verification.Id == id))
            ?? throw new RpcException(RpcException.InvalidParams, $"No requirement of the system is {id}, or is verified by it.");
        return Trace(snapshot, requirement);
    }

    // A requirement from the system to the code and the tests: what satisfies it, the design elements that realize it, the
    // code that names the operations that it binds, and the tests that name its verification cases.
    private object Trace(Snapshot snapshot, RequirementTrace requirement)
    {
        var workspace = snapshot.Workspace!;
        var verifications = requirement.Verifications.Select(verification => verification.Id).ToHashSet(StringComparer.Ordinal);
        var operations = requirement.Realizations.Select(realization => realization.Operation).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var found = Occurrences(workspace, operations.Concat(verifications).ToArray());
        return new
        {
            requirement = new { id = requirement.Id, name = requirement.Name, text = requirement.Text, location = Located(snapshot, requirement.Location) },
            satisfiedBy = requirement.SatisfiedBy.Select(satisfier => new
            {
                id = satisfier.Id, name = satisfier.Name, keyword = satisfier.Keyword, location = satisfier.Location == null ? null : Located(snapshot, satisfier.Location)
            }),
            realizations = requirement.Realizations.Select(realization => new
            {
                action = realization.Action, plan = realization.Plan, operation = realization.Operation, target = realization.Target, location = Designed(realization.Target)
            }),
            unrealized = requirement.Unrealized,
            verifications = requirement.Verifications.Select(verification => new
            {
                id = verification.Id, name = verification.Name, text = verification.Text, verdict = "pending", location = Located(snapshot, verification.Location),
                scenario = verification.Scenario,
                interactions = verification.Interactions.Select(interaction => new { target = interaction, location = Designed(interaction) })
            }),
            code = found.Where(hit => operations.Contains(hit.Id)).Select(hit => hit.Shown),
            tests = found.Where(hit => verifications.Contains(hit.Id)).Select(hit => hit.Shown)
        };
    }

    // Where an ID is written in the generated workspaces of the plans and packages, such as Orders.CSharp and Contracts.PHP.
    private List<(string Id, object Shown)> Occurrences(DesignWorkspace workspace, IReadOnlyList<string> ids)
    {
        var hits = new List<(string, object)>();
        if (ids.Count == 0 || workspace.Manifest == null) return hits;
        var units = workspace.Manifest.Plans.Select(plan => plan.Name).Concat(workspace.Manifest.Packages.Select(package => package.Name)).ToHashSet(StringComparer.Ordinal);
        var folder = Code ?? root;
        if (!Directory.Exists(folder)) return hits;
        var pattern = new Regex($"(?<![\\w:-])({string.Join('|', ids.Select(Regex.Escape))})(?![\\w:-])", RegexOptions.CultureInvariant);
        foreach (var directory in Directory.EnumerateDirectories(folder).Where(directory => Path.GetFileName(directory) is var name && name.IndexOf('.') is > 0 and var dot && units.Contains(name[..dot]))
                     .Order(StringComparer.Ordinal))
            foreach (var file in Sources(directory))
            {
                var lines = File.ReadAllLines(file);
                for (var line = 0; line < lines.Length; line++)
                    foreach (Match match in pattern.Matches(lines[line]))
                        hits.Add((match.Value, new
                        {
                            id = match.Value,
                            file = Path.GetRelativePath(root, file).Replace('\\', '/'),
                            text = lines[line].Trim(),
                            location = new { uri = new Uri(file).AbsoluteUri, range = new { start = new { line, character = match.Index }, end = new { line, character = match.Index + match.Length } } }
                        }));
            }
        return hits;
    }

    // The source files of a workspace: not its dependencies, its builds nor the folders that tools keep.
    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase) { ".cs", ".php", ".ps1", ".psm1", ".psd1", ".py", ".rs", ".ts", ".mts" };
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "artifacts", "node_modules", "vendor", "target", "dist", "coverage", "Registries" };

    private static IEnumerable<string> Sources(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory).Order(StringComparer.Ordinal))
            if (SourceExtensions.Contains(Path.GetExtension(file)) && new FileInfo(file).Length < 2_000_000) yield return file;
        foreach (var child in Directory.EnumerateDirectories(directory).Order(StringComparer.Ordinal))
            if (Path.GetFileName(child) is var name && !name.StartsWith('.') && !Skipped.Contains(name))
                foreach (var file in Sources(child)) yield return file;
    }

    // An element of a derived UML file under .rac/models, as resource#id, at the line of its xmi:id when the file is there.
    private object? Designed(string target)
    {
        var at = target.IndexOf('#');
        var file = Path.Combine(root, DesignWorkspace.Cache, target[..at]);
        if (at <= 0 || !File.Exists(file)) return null;
        var lines = File.ReadAllLines(file);
        var marker = $"xmi:id=\"{target[(at + 1)..]}\"";
        for (var line = 0; line < lines.Length; line++)
            if (lines[line].IndexOf(marker, StringComparison.Ordinal) is >= 0 and var column)
                return new { uri = new Uri(file).AbsoluteUri, range = new { start = new { line, character = column }, end = new { line, character = column + marker.Length } } };
        return null;
    }

    // ---- From a place to the trace, and back ----

    private async Task<object?> AtAsync(JsonNode? parameters, CancellationToken cancel)
    {
        var snapshot = await CurrentAsync(cancel);
        var path = Relative(parameters?["textDocument"]?["uri"]?.GetValue<string>() ?? "") ?? throw new RpcException(RpcException.InvalidParams, "The file is not in the system workspace.");
        var model = snapshot.Workspace?.Model;
        var file = model?.Files.FirstOrDefault(each => each.Path == path);
        if (model == null || file == null) return null;
        var offset = Offset(file.Text, parameters!["position"]!["line"]!.GetValue<int>(), parameters["position"]!["character"]!.GetValue<int>());
        var element = model.Elements().Where(element => element.File == path && element.Span.Start <= offset && offset <= element.Span.End && element.Keyword is not ("doc" or "metadata"))
            .OrderBy(element => element.Span.Length).FirstOrDefault();
        if (element == null) return null;
        var designs = snapshot.Workspace!.Designs;
        // The requirements that the element is part of the trace of: itself, what it verifies or what it satisfies, nearest owner first.
        var related = new List<string>();
        for (var step = element; step != null && related.Count == 0; step = step.Owner)
            related.AddRange((designs?.Requirements ?? []).Where(requirement => requirement.Id == step.Identity || requirement.Verifications.Any(verification => verification.Id == step.Identity)
                || requirement.SatisfiedBy.Any(satisfier => satisfier.Id == step.Identity)).Select(requirement => requirement.Id));
        return new
        {
            element = Element(snapshot, element),
            requirements = related.Distinct(StringComparer.Ordinal),
            design = (designs?.Correspondences ?? []).Where(correspondence => correspondence.Source == element.Identity && correspondence.Target != null)
                .Select(correspondence => new { role = correspondence.Role, target = correspondence.Target, location = Designed(correspondence.Target!) })
        };
    }

    // From an ID that code, a test or a UML file names back to the element of the system: a persistent ID, an operation
    // that the system binds, such as SAGA:OP-HANDLE, or the xmi:id of a derived element.
    private async Task<object?> LocateAsync(JsonNode? parameters, CancellationToken cancel)
    {
        var id = parameters?["id"]?.GetValue<string>() ?? throw new RpcException(RpcException.InvalidParams, "Give an ID.");
        var snapshot = await CurrentAsync(cancel);
        if (snapshot.Workspace?.Model is not { } model) return null;
        var designs = snapshot.Workspace.Designs;
        var identity = model.Ids.ContainsKey(id) ? id
            : designs?.Requirements.SelectMany(requirement => requirement.Realizations).FirstOrDefault(realization => realization.Operation == id)?.Action
            ?? designs?.Correspondences.FirstOrDefault(correspondence => correspondence.Target is { } target && (target == id || target.EndsWith("#" + id, StringComparison.Ordinal)))?.Source;
        return identity == null || Find(model, identity) is not { } element ? null : Element(snapshot, element);
    }

    private object Element(Snapshot snapshot, SysmlElement element) => new
    {
        identity = element.Identity, keyword = element.Keyword, name = element.Name, location = Located(snapshot, element.NameSpan.ToString())
    };

    private static SysmlElement? Find(SysmlModel model, string identity) => model.Ids.GetValueOrDefault(identity) ?? model.Find(identity);

    // ---- Edits as reviewed proposals ----

    // What an edit does to the element that it names.
    private enum Kind { Rename, Retype, Multiplicity }

    // An edit that the editor asked for: the element by its ID, and its new name, type or multiplicity.
    private sealed record Change(Kind Kind, string Id, string Value);

    // An edit of an element of the system, with every place that it changes, and what it changes in the designs. Nothing
    // is written: the editor shows the proposal, confirms its token, and applies the edit as one operation.
    private async Task<object?> ProposeAsync(Kind kind, JsonNode? parameters, string field, CancellationToken cancel)
    {
        var id = parameters?["id"]?.GetValue<string>() ?? throw new RpcException(RpcException.InvalidParams, "Give the ID of the element to change.");
        var value = parameters[field]?.GetValue<string>() ?? throw new RpcException(RpcException.InvalidParams, $"Give the new {field}.");
        var change = new Change(kind, id, kind == Kind.Multiplicity ? Bounds(value) : value.Trim());
        var snapshot = await CurrentAsync(cancel);
        var (token, edits, proposed) = Propose(snapshot, change);
        var model = snapshot.Workspace!.Model!;
        lock (proposals) proposals[token] = change;
        var before = UmlFacts.Of(snapshot.Workspace.Designs?.Resources ?? []);
        var after = proposed.Designs is { } designs ? UmlFacts.Of(designs.Resources) : null;
        var name = Find(model, id)!.Name;
        return new
        {
            token,
            title = kind switch
            {
                Kind.Rename => $"Rename {name} to {change.Value}",
                Kind.Retype => $"Type {name} by {change.Value}",
                _ => $"Give {name} the multiplicity {change.Value}"
            },
            edit = new
            {
                changes = edits.GroupBy(edit => edit.Span.File, StringComparer.Ordinal).ToDictionary(group => UriOf(group.Key), group => group.Select(edit => new
                {
                    range = Span(model, edit.Span), newText = edit.Text
                }))
            },
            changes = after == null ? [] : UmlFacts.Compare(before, after).Select(each => each.ToString()).ToArray(),
            diagnostics = proposed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(diagnostic => diagnostic.ToString())
        };
    }

    // A multiplicity as SysML writes it, with its brackets: 0..1 gives [0..1].
    private static string Bounds(string value)
    {
        var written = value.Trim();
        if (!written.StartsWith('[')) written = $"[{written}]";
        var match = MultiplicityPattern().Match(written);
        if (!match.Success) throw new RpcException(RpcException.InvalidParams, $"{value} is not a multiplicity of SysML: write [0..1], [1..*], [*] or [2].");
        if (match.Groups["upper"].Success && match.Groups["upper"].Value != "*" && match.Groups["lower"].Value != "*"
            && long.Parse(match.Groups["upper"].Value) < long.Parse(match.Groups["lower"].Value))
            throw new RpcException(RpcException.InvalidParams, $"{value} has an upper bound below its lower bound.");
        if (match.Groups["upper"].Success && match.Groups["lower"].Value == "*") throw new RpcException(RpcException.InvalidParams, $"{value} has * as its lower bound.");
        return written;
    }

    [GeneratedRegex(@"\A\[(?<lower>\d+|\*)(\.\.(?<upper>\d+|\*))?\]\z")]
    private static partial Regex MultiplicityPattern();

    [GeneratedRegex(@"\A[A-Za-z_][A-Za-z0-9_]*(::[A-Za-z_][A-Za-z0-9_]*)*\z")]
    private static partial Regex TypePattern();

    // Whether a proposal is still the one that the current texts give: the editor confirms it just before it applies it.
    private async Task<object?> ConfirmAsync(JsonNode? parameters, CancellationToken cancel)
    {
        var token = parameters?["token"]?.GetValue<string>() ?? throw new RpcException(RpcException.InvalidParams, "Give the token of the proposal.");
        Change? change;
        lock (proposals)
            if (!proposals.TryGetValue(token, out change)) return new { current = false, reason = "RaC made no such proposal." };
        var snapshot = await CurrentAsync(cancel);
        try
        {
            return Propose(snapshot, change).Token == token ? new { current = true, reason = (string?)null }
                : new { current = false, reason = (string?)"The system changed since the proposal was made: ask for it again." };
        }
        catch (RpcException error)
        {
            return new { current = false, reason = (string?)error.Message };
        }
    }

    private (string Token, IReadOnlyList<SysmlEdit> Edits, DesignWorkspace Proposed) Propose(Snapshot snapshot, Change change)
    {
        var model = snapshot.Workspace?.Model ?? throw new RpcException(RpcException.RequestFailed, snapshot.Message ?? "The system cannot be read.");
        var element = Find(model, change.Id) ?? throw new RpcException(RpcException.InvalidParams, $"No element of the system is {change.Id}.");
        if (change.Kind == Kind.Retype && !TypePattern().IsMatch(change.Value))
            throw new RpcException(RpcException.InvalidParams, $"'{change.Value}' is not the name of a definition: write a name such as String, or a qualified one such as ScalarValues::String.");
        IReadOnlyList<SysmlEdit> edits;
        try
        {
            edits = change.Kind switch
            {
                Kind.Rename => SysmlEdits.Rename(model, element, change.Value),
                Kind.Retype => SysmlEdits.Retype(element, change.Value),
                _ => SysmlEdits.Rebound(element, change.Value)
            };
        }
        catch (ArgumentException error)
        {
            throw new RpcException(RpcException.InvalidParams, error.Message);
        }
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        lock (open)
            foreach (var (path, text) in open) texts[path] = text;
        foreach (var file in model.Files.Where(file => edits.Any(edit => edit.Span.File == file.Path))) texts[file.Path] = SysmlEdits.Apply(file, edits);
        var proposed = DesignWorkspace.Load(manifest, texts);
        // The proposal is the inputs that it was made from and what it changes in them.
        var digest = new StringBuilder($"{change.Kind}\n{change.Id}\n{change.Value}\n");
        foreach (var (path, hash) in snapshot.Workspace!.Sources) digest.Append(path).Append(' ').Append(hash).Append('\n');
        foreach (var edit in edits) digest.Append(edit.Span).Append(' ').Append(edit.Text).Append('\n');
        return ($"{change.Kind.ToString().ToLowerInvariant()}:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(digest.ToString())))[..32]}", edits, proposed);
    }

    // ---- Places ----

    // A path from the root of the workspace, with /, for a file URI inside it; null for one outside it.
    private string? Relative(string uri)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !parsed.IsFile) return null;
        var path = Uri.UnescapeDataString(parsed.AbsolutePath);
        if (OperatingSystem.IsWindows() && path.Length > 2 && path[0] == '/' && path[2] == ':') path = path[1..];
        var relative = Path.GetRelativePath(root, Path.GetFullPath(path)).Replace('\\', '/');
        return relative.StartsWith("../", StringComparison.Ordinal) || relative == ".." || Path.IsPathRooted(relative) ? null : relative;
    }

    private string UriOf(string path) => new Uri(Path.Combine(root, path)).AbsoluteUri;

    [GeneratedRegex(@"\A(?<path>.+)\((?<line>\d+),(?<column>\d+)\)\z")]
    private static partial Regex LocationPattern();

    private static (string Path, int Line, int Column)? Place(string location) =>
        LocationPattern().Match(location) is { Success: true } match ? (match.Groups["path"].Value, int.Parse(match.Groups["line"].Value), int.Parse(match.Groups["column"].Value)) : null;

    // A location of a diagnostic or of an element, file(line,column), as an LSP location over the word that it starts.
    private object? Located(Snapshot snapshot, string location) =>
        Place(location) is { } place ? new { uri = UriOf(place.Path), range = Range(snapshot, place.Path, place.Line, place.Column) } : null;

    private object Range(Snapshot snapshot, string path, int line, int column)
    {
        var text = Text(snapshot, path);
        var lines = text?.Split('\n');
        var start = column - 1;
        var end = start;
        if (lines != null && line - 1 < lines.Length)
        {
            var content = lines[line - 1];
            while (end < content.Length && (char.IsLetterOrDigit(content[end]) || content[end] is '_' or '-' or ':' or '\'')) end++;
        }
        return new { start = new { line = line - 1, character = start }, end = new { line = line - 1, character = Math.Max(end, start + 1) } };
    }

    private string? Text(Snapshot snapshot, string path)
    {
        if (snapshot.Workspace?.Model?.Files.FirstOrDefault(file => file.Path == path) is { } file) return file.Text;
        lock (open)
            if (open.TryGetValue(path, out var text)) return text;
        var full = Path.Combine(root, path);
        return File.Exists(full) ? File.ReadAllText(full).Replace("\r\n", "\n", StringComparison.Ordinal) : null;
    }

    private static object Span(SysmlModel model, SourceSpan span)
    {
        var text = model.Files.First(file => file.Path == span.File).Text;
        return new { start = Position(text, span.Start), end = Position(text, span.End) };
    }

    // An offset of a text with LF line ends as an LSP position: a line from 0 and a character in UTF-16 units, which the
    // same text with CR LF line ends has too.
    private static object Position(string text, int offset)
    {
        var start = text.LastIndexOf('\n', Math.Max(0, offset - 1));
        if (offset == 0) start = -1;
        var line = 0;
        for (var at = 0; at < offset; at++) if (text[at] == '\n') line++;
        return new { line, character = offset - start - 1 };
    }

    private static int Offset(string text, int line, int character)
    {
        var offset = 0;
        for (var at = 0; at < line && offset < text.Length; at++)
        {
            var next = text.IndexOf('\n', offset);
            if (next < 0) return text.Length;
            offset = next + 1;
        }
        return Math.Min(text.Length, offset + character);
    }
}
