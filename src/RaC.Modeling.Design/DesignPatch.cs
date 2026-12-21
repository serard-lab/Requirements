using System.Text;
using RaC.Interchange.CSharp;
using RaC.Interchange.Sysml;
using RaC.Modeling.Transformations;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;

namespace RaC.Modeling.Design;

/// <summary>What a patch would change in the code, computed in memory. Nothing was written.</summary>
public sealed class Patching
{
    public required DesignStatus Status { get; init; }
    public IReadOnlyList<ModelDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>Why nothing can be patched, when the findings do not say it.</summary>
    public string? Message { get; init; }

    /// <summary>The out-of-sync findings that the patch resolves.</summary>
    public IReadOnlyList<InspectionFinding> Patched { get; init; } = [];

    /// <summary>What the code still does not follow afterwards, and why the patch leaves it: each names what resolves it.</summary>
    public IReadOnlyList<InspectionFinding> Left { get; init; } = [];

    /// <summary>Every file that applying would write, move away or create: the code, then the records of what it agrees with.</summary>
    public IReadOnlyList<FilePreview> Files { get; init; } = [];

    /// <summary>Each changed C# file, by its path from the root of the system workspace, with its text before and after the patch.</summary>
    public IReadOnlyList<(string Path, string? Before, string? After)> Texts { get; init; } = [];

    /// <summary>Names the operation, the plan and a digest of everything that was read and is written. Null when there is nothing to apply.</summary>
    public string? Token { get; init; }

    internal IReadOnlyList<(string File, string Shown, string? Text)>? Writes { get; init; }
}

/// <summary>
/// The forward direction for code that its author owns: a change of the system that the code did not follow, which an
/// inspection reports as out of sync, made in the code. C# only: a rename is Roslyn's own, over every C# workspace of the
/// system, so that each use follows; a new type changes the declaration, and the code that uses it is its author's.
/// RaC's own files, such as a codec, are left to rac design generate. The patched code is read again before anything is
/// written: what is still out of sync is reported, and the records of what the code agrees with move with it.
/// </summary>
public static class DesignPatcher
{
    private const string Operation = "patch";
    private const int Rounds = 4;

    /// <summary>Whether a token of rac design is one of a patch.</summary>
    public static bool IsPatch(string token) => token.StartsWith(Operation + ":", StringComparison.Ordinal);

    /// <summary>The plan that a token of a patch names, or null when it is not one.</summary>
    public static string? Plan(string token) => token.Split(':') is [Operation, var selection, _] && selection.Split('@') is [{ Length: > 0 } plan, "csharp"] ? plan : null;

    /// <summary>Tells what patching the C# of a plan, and of the packages that it imports, would change. Nothing is written.</summary>
    /// <param name="written">Writes a type of the design as C#, as the generator does.</param>
    public static Patching Preview(DesignWorkspace workspace, string plan, CSharpCode code, Func<TypeRef, string> written)
    {
        var first = DesignInspector.Preview(workspace, plan, code);
        if (first.Status == DesignStatus.Invalid) return new() { Status = DesignStatus.Invalid, Diagnostics = first.Diagnostics, Message = first.Message ?? "Nothing is patched: the inputs have errors." };
        var derivation = workspace.Derive();
        if (derivation.Status == DesignStatus.Pending)
            return new() { Status = DesignStatus.Invalid, Diagnostics = derivation.Diagnostics, Message = $"Nothing is patched: the designs have {derivation.Changes.Count} changes that nobody accepted. The code follows an accepted design only: review rac design derive --diff and apply it, then patch." };
        var designs = workspace.Designs!;
        var unit = designs.Allocation.Plans.First(candidate => candidate.Plan.Id == plan || candidate.Plan.Name == plan);
        var root = Path.GetFullPath(code.Output ?? workspace.Root);

        // Every C# workspace of the system, so that a rename in a shared package reaches each plan that uses it.
        var products = new Dictionary<string, string>(StringComparer.Ordinal);
        var imports = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (id, imported) in designs.Allocation.Packages.Select(package => (package.Package.Id, package.Imports.Select(import => import.Package.Id).ToArray()))
                     .Concat(designs.Allocation.Plans.Select(each => (each.Plan.Id, each.Imports.Select(import => import.Package.Id).ToArray()))))
            if (UmlToProduct.Project(designs, id).Model?.Product is { } product)
            {
                products[id] = product.Name;
                imports[id] = imported;
            }
        var texts = new Dictionary<string, string?>(StringComparer.Ordinal);
        var read = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, name) in products)
        {
            var folder = Path.Combine(root, code.Folder(name));
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Select(Path.GetFullPath))
                if (!Path.GetRelativePath(folder, file).Replace('\\', '/').Split('/')[..^1].Any(each => each is "bin" or "obj")) read[file] = File.ReadAllText(file);
        }
        CSharpProject[] Projects() => [.. products.Where(product => Directory.Exists(Path.Combine(root, code.Folder(product.Value)))).Select(product =>
        {
            var folder = Path.GetFullPath(Path.Combine(root, code.Folder(product.Value))) + Path.DirectorySeparatorChar;
            var files = read.Keys.Concat(texts.Keys).Distinct(StringComparer.Ordinal).Where(file => file.StartsWith(folder, StringComparison.Ordinal) && (!texts.TryGetValue(file, out var text) || text != null));
            return new CSharpProject(product.Value + code.Suffix, [.. files.Order(StringComparer.Ordinal).Select(file => new CSharpSource(file, texts.GetValueOrDefault(file) ?? read[file]))],
                [.. imports[product.Key].Where(products.ContainsKey).Select(imported => products[imported] + code.Suffix)]);
        })];

        // Patch, read again, and patch what the next reading shows, such as the type of a field that a rename hid.
        var patched = new List<InspectionFinding>();
        var refused = new List<string>();
        var inspection = first;
        string? before = null;
        for (var round = 0; round < Rounds; round++)
        {
            var fixes = inspection.Findings.Where(finding => finding is { Kind: FindingKind.OutOfSync, Fix: not null } && products.ContainsKey(finding.Unit)).ToList();
            var asked = string.Join("\n", fixes.Select(finding => finding.Fix!.ToString()));
            if (fixes.Count == 0 || asked == before) break;
            before = asked;
            CSharpChange Change(InspectionFinding finding) => finding.Fix switch
            {
                CodeRename rename => new CSharpRename(products[finding.Unit] + code.Suffix, rename.Type, rename.Member, rename.Name),
                CodeRetype retype => new CSharpRetype(products[finding.Unit] + code.Suffix, retype.Type, retype.Member, written(retype.To)),
                _ => throw new InvalidOperationException($"No change of C# makes {finding.Fix}.")
            };
            var patch = CSharpPatcher.Patch(Projects(), [.. fixes.Select(Change)]);
            refused.AddRange(patch.Refused);
            foreach (var change in patch.Changed)
            {
                if (change.NewPath != change.Path) texts[change.Path] = null;
                texts[Path.GetFullPath(change.NewPath)] = change.Text;
            }
            patched.AddRange(fixes);
            inspection = DesignInspector.Preview(workspace, plan, code with { Overlay = texts });
            if (inspection.Status == DesignStatus.Invalid)
                return new() { Status = DesignStatus.Invalid, Diagnostics = inspection.Diagnostics, Message = $"Nothing is patched: the patched code does not read back. {inspection.Message}" };
        }

        // What the patch leaves: anything still out of sync, and the files that RaC writes itself.
        var left = inspection.Findings.Where(finding => finding.Kind == FindingKind.OutOfSync).ToList();
        patched.RemoveAll(finding => left.Any(other => other.Element == finding.Element && other.Fix?.GetType() == finding.Fix?.GetType()));
        var generated = texts.Keys.Where(file => file.EndsWith(".g.cs", StringComparison.Ordinal)).ToList();
        var writes = new List<(string File, string Shown, string? Text)>();
        string Shown(string file) => Path.GetRelativePath(workspace.Root, file).Replace('\\', '/');
        foreach (var (file, text) in texts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            if (!generated.Contains(file) && (text == null ? read.ContainsKey(file) : !read.TryGetValue(file, out var was) || was != text)) writes.Add((file, Shown(file), text));
        if (patched.Count > 0 && inspection.Writes is { } after) writes.AddRange(after.Records.Select(record => (record.File, record.Shown, (string?)record.Content)));

        var diagnostics = new List<ModelDiagnostic>(first.Diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information));
        diagnostics.AddRange(refused.Select(reason => new ModelDiagnostic("patch-refused", DiagnosticSeverity.Warning, reason) { Resolution = "Make the change in the code yourself." }));
        if (generated.Count > 0)
            diagnostics.Add(new("patch-generated", DiagnosticSeverity.Information, $"RaC's own files use what the patch renames: {string.Join(", ", generated.Select(Shown))}. rac design generate writes them again from the design.")
                { Resolution = "Run rac design generate after the patch." });
        string? token = null;
        if (writes.Count > 0)
        {
            var digest = new StringBuilder($"{Operation}\n{unit.Plan.Id}@csharp\n{Rules.Version} {CSharpSourceReader.Version}\n{workspace.Derive().Token}\n");
            foreach (var (file, text) in read) digest.Append($"read {Shown(file)}={DesignWorkspace.Digest(text)}\n");
            foreach (var (_, shown, text) in writes) digest.Append($"write {shown}={(text == null ? "-" : DesignWorkspace.Digest(text))}\n");
            token = $"{Operation}:{unit.Plan.Id}@csharp:{DesignWorkspace.Digest(digest.ToString())[..32]}";
        }
        return new()
        {
            Status = token == null ? DesignStatus.Clean : DesignStatus.Pending,
            Diagnostics = diagnostics,
            Patched = patched,
            Left = left,
            Files = [.. writes.Select(write => new FilePreview(write.Shown, write.Text == null ? "remove" : File.Exists(write.File) ? "update" : "create"))],
            Texts = [.. writes.Where(write => write.File.EndsWith(".cs", StringComparison.Ordinal)).Select(write => (write.Shown, read.GetValueOrDefault(write.File), write.Text))],
            Token = token,
            Message = token != null ? null : left.Count > 0 ? "Nothing can be patched: what is out of sync has no change of C# that RaC makes." : "The code follows its design: nothing to patch.",
            Writes = writes
        };
    }

    /// <summary>
    /// Writes what a reviewed patch would change: the C# files, then the records of what the code agrees with. An apply
    /// that did not end is undone first. The patch is computed again: when it is not the one that the token names, nothing
    /// is written. The code is read again once it is written, and every file gets its bytes back when what the patch
    /// resolved is still out of sync, or when a write fails.
    /// </summary>
    public static ApplyResult Apply(string manifest, string proposal, CSharpCode code, Func<TypeRef, string> written)
    {
        if (Plan(proposal) is not { } plan) throw new ArgumentException($"'{proposal}' is not a token of rac design patch.");
        var restored = DesignWorkspace.Recover(manifest);
        var workspace = DesignWorkspace.Load(manifest);
        var patching = Preview(workspace, plan, code, written);
        if (patching.Status == DesignStatus.Invalid) return new(DesignStatus.Invalid, patching.Message ?? "Nothing was written: the inputs have errors.", []);
        if (patching.Token != proposal || patching.Writes is not { } writes)
            return new(DesignStatus.Conflict, $"Nothing was written: the patch {proposal} is not what the files give now{(patching.Token == null ? ", which is nothing to patch" : $", which is {patching.Token}")}. Review rac design patch --diff again.", []);

        var done = new List<FilePreview>();
        var transaction = new FileTransaction(workspace.Root, DesignWorkspace.JournalFolder);
        try
        {
            foreach (var (file, shown, text) in writes)
            {
                if (text == null)
                {
                    transaction.Delete(file);
                    done.Add(new(shown, "remove"));
                    continue;
                }
                var exists = File.Exists(file);
                // The author's byte order mark stays: Roslyn changed the text, and the line ends are in it.
                var bom = exists && File.ReadAllBytes(file) is [0xEF, 0xBB, 0xBF, ..];
                if (transaction.Write(file, [.. bom ? new byte[] { 0xEF, 0xBB, 0xBF } : [], .. Encoding.UTF8.GetBytes(text)])) done.Add(new(shown, exists ? "update" : "create"));
            }
            var again = DesignInspector.Preview(DesignWorkspace.Load(manifest), plan, code);
            var lost = patching.Patched.Where(finding => again.Findings.Any(other => other.Kind == FindingKind.OutOfSync && other.Element == finding.Element && other.Fix?.GetType() == finding.Fix?.GetType())).ToList();
            if (lost.Count > 0)
            {
                transaction.Rollback();
                return new(DesignStatus.Conflict, $"Nothing was kept: once written, the code still does not follow {string.Join(", ", lost.Select(finding => finding.Subject))}. Make the change yourself.", []);
            }
            transaction.Commit();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            var back = transaction.Rollback();
            return new(DesignStatus.Conflict, $"Nothing was kept: {error.Message} {back.Count} files have their bytes back.", []);
        }
        var recovered = restored.Count > 0 ? $" An earlier apply had not ended: {restored.Count} files were restored first." : "";
        return new(DesignStatus.Clean, $"{done.Count} files were written.{recovered}", done);
    }
}
