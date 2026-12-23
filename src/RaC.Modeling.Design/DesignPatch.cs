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

/// <summary>A product of the system whose code a patch may change, as a patcher of a language is told it.</summary>
/// <param name="Name">The name of the product, such as Contracts.</param>
/// <param name="Directory">Its workspace, from the folder that holds the workspaces, such as Contracts.TypeScript.</param>
/// <param name="Imports">The names of the products that it uses.</param>
public sealed record PatchedProduct(string Name, string Directory, IReadOnlyList<string> Imports);

/// <summary>A change that the code of a product must make, as an out-of-sync finding asks for it.</summary>
/// <param name="File">The file that declares what changes, from the folder that holds the workspaces.</param>
/// <param name="Line">The line of the declaration, from 1, as the parser of the language read it.</param>
/// <param name="Column">The column of the declaration, from 1.</param>
public sealed record CodeChange(string Product, string File, int Line, int Column, CodeFix Fix);

/// <summary>
/// Makes the changes in the files under a folder that holds the workspaces, with the semantic rename of a language, and
/// returns why it refused each change that it did not make.
/// </summary>
/// <param name="tools">A folder of the system workspace that outlives the copy, where the patcher may install its tools once.</param>
public delegate IReadOnlyList<string> FilePatcher(string root, IReadOnlyList<PatchedProduct> products, IReadOnlyList<CodeChange> changes, string tools);

/// <summary>
/// The forward direction for code that its author owns: a change of the system that the code did not follow, which an
/// inspection reports as out of sync, made in the code. A rename is the language's own, over every workspace of the
/// system in that language, so that each use follows: Roslyn's for C#, and a <see cref="FilePatcher"/> for another
/// language. A new type changes the declaration, and the code that uses it is its author's. RaC's own files, such as a
/// codec, are left to rac design generate. The patched code is read again before anything is written: what is still out
/// of sync is reported, and the records of what the code agrees with move with it.
/// </summary>
public static class DesignPatcher
{
    private const string Operation = "patch";
    private const int Rounds = 4;

    // The folder of what RaC writes for itself in a workspace, such as the parsers that rac design inspect installs.
    private const string RacFolder = ".rac";

    /// <summary>Whether a token of rac design is one of a patch.</summary>
    public static bool IsPatch(string token) => token.StartsWith(Operation + ":", StringComparison.Ordinal);

    /// <summary>The plan that a token of a patch names, or null when it is not one.</summary>
    public static string? Plan(string token) => Selection(token)?.Plan;

    /// <summary>The plan and the language that a token of a patch names, or null when it is not one.</summary>
    public static (string Plan, string Language)? Selection(string token) =>
        token.Split(':') is [Operation, var selection, _] && selection.Split('@') is [{ Length: > 0 } plan, { Length: > 0 } language] ? (plan, language) : null;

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
    public static ApplyResult Apply(string manifest, string proposal, CSharpCode code, Func<TypeRef, string> written) =>
        Apply(manifest, proposal, workspace => Preview(workspace, Plan(proposal)!, code, written), workspace => DesignInspector.Preview(workspace, Plan(proposal)!, code));

    private static ApplyResult Apply(string manifest, string proposal, Func<DesignWorkspace, Patching> preview, Func<DesignWorkspace, Inspection> inspect)
    {
        if (Plan(proposal) == null) throw new ArgumentException($"'{proposal}' is not a token of rac design patch.");
        var restored = DesignWorkspace.Recover(manifest);
        var workspace = DesignWorkspace.Load(manifest);
        var patching = preview(workspace);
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
            var again = inspect(DesignWorkspace.Load(manifest));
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

    // Folders of dependencies and of builds, which a patch neither reads nor copies, except the tools that RaC installs in .rac/inspect.
    private static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", "node_modules", "vendor", "target", "dist", ".venv", "__pycache__" };

    /// <summary>
    /// Tells what patching the code of a plan in another language than C#, and of the packages that it imports, would
    /// change. The workspaces of the language are copied to .rac/patch, the patcher changes the copy, and the copy is read
    /// again with the language's parser, in rounds. Nothing is written outside the copy, which is removed afterwards.
    /// </summary>
    public static Patching Preview(DesignWorkspace workspace, string plan, ProductCode code, FilePatcher patcher)
    {
        var first = DesignInspector.Preview(workspace, plan, code);
        if (first.Status == DesignStatus.Invalid) return new() { Status = DesignStatus.Invalid, Diagnostics = first.Diagnostics, Message = first.Message ?? "Nothing is patched: the inputs have errors." };
        var derivation = workspace.Derive();
        if (derivation.Status == DesignStatus.Pending)
            return new() { Status = DesignStatus.Invalid, Diagnostics = derivation.Diagnostics, Message = $"Nothing is patched: the designs have {derivation.Changes.Count} changes that nobody accepted. The code follows an accepted design only: review rac design derive --diff and apply it, then patch." };
        var designs = workspace.Designs!;
        var unit = designs.Allocation.Plans.First(candidate => candidate.Plan.Id == plan || candidate.Plan.Name == plan);
        var root = Path.GetFullPath(code.Output ?? workspace.Root);

        // Every workspace of the language in the system, so that a rename in a shared package reaches each plan that uses it.
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var products = new List<PatchedProduct>();
        var units = designs.Allocation.Packages.Select(package => (package.Package.Id, Imports: package.Imports.Select(import => import.Package.Id).ToArray()))
            .Concat(designs.Allocation.Plans.Select(each => (each.Plan.Id, Imports: each.Imports.Select(import => import.Package.Id).ToArray()))).ToArray();
        foreach (var (id, _) in units)
            if (UmlToProduct.Project(designs, id).Model?.Product is { } product && Directory.Exists(Path.Combine(root, code.Folder(product.Name)))) ids[id] = product.Name;
        foreach (var (id, imported) in units.Where(each => ids.ContainsKey(each.Id)))
            products.Add(new(ids[id], code.Folder(ids[id]), [.. imported.Where(ids.ContainsKey).Select(each => ids[each])]));

        // The files of the code, without what a build or RaC writes: the records of a workspace and RaC's own files.
        var read = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var owned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var product in products)
        {
            foreach (var file in Files(Path.Combine(root, product.Directory))) read[$"{product.Directory}/{file}"] = File.ReadAllText(Path.Combine(root, product.Directory, file));
            foreach (var file in Generated(Path.Combine(root, product.Directory))) owned.Add($"{product.Directory}/{file}");
        }

        var copy = Path.Combine(workspace.Root, RacFolder, "patch", Guid.NewGuid().ToString("N")[..12]);
        try
        {
            foreach (var product in products) Copy(Path.Combine(root, product.Directory), Path.Combine(copy, product.Directory));
            var patched = new List<InspectionFinding>();
            var refused = new List<string>();
            var inspection = first;
            string? before = null;
            for (var round = 0; round < Rounds; round++)
            {
                var fixes = inspection.Findings.Where(finding => finding is { Kind: FindingKind.OutOfSync, Fix: not null, Location: not null } && ids.ContainsKey(finding.Unit)).ToList();
                var asked = string.Join("\n", fixes.Select(finding => finding.Fix!.ToString()));
                if (fixes.Count == 0 || asked == before) break;
                before = asked;
                refused.AddRange(patcher(copy, products, [.. fixes.Select(finding => Change(ids[finding.Unit], finding))], Path.Combine(workspace.Root, RacFolder, "patch-tools")));
                patched.AddRange(fixes);
                inspection = DesignInspector.Preview(workspace, plan, code with { Output = copy });
                if (inspection.Status == DesignStatus.Invalid)
                    return new() { Status = DesignStatus.Invalid, Diagnostics = inspection.Diagnostics, Message = $"Nothing is patched: the patched code does not read back. {inspection.Message}" };
            }

            var left = inspection.Findings.Where(finding => finding.Kind == FindingKind.OutOfSync).ToList();
            patched.RemoveAll(finding => left.Any(other => other.Element == finding.Element && other.Fix?.GetType() == finding.Fix?.GetType()));
            // What the copy has now, against the files: each changed, new or removed file of the code.
            var now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var product in products)
                foreach (var file in Files(Path.Combine(copy, product.Directory))) now[$"{product.Directory}/{file}"] = File.ReadAllText(Path.Combine(copy, product.Directory, file));
            var generated = now.Keys.Concat(read.Keys).Distinct(StringComparer.Ordinal).Where(owned.Contains).Where(file => now.GetValueOrDefault(file) != read.GetValueOrDefault(file)).ToList();
            var writes = new List<(string File, string Shown, string? Text)>();
            string Shown(string file) => Path.GetRelativePath(workspace.Root, file).Replace('\\', '/');
            foreach (var file in now.Keys.Concat(read.Keys).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Where(file => !owned.Contains(file)))
                if (now.GetValueOrDefault(file) is var text && text != read.GetValueOrDefault(file))
                    writes.Add((Path.Combine(root, file), Shown(Path.Combine(root, file)), text));
            if (patched.Count > 0 && inspection.Writes is { } after)
                writes.AddRange(after.Records.Select(record => (Path.Combine(root, record.Shown), Shown(Path.Combine(root, record.Shown)), (string?)record.Content)));

            var diagnostics = new List<ModelDiagnostic>(first.Diagnostics.Where(diagnostic => diagnostic.Severity != DiagnosticSeverity.Information));
            diagnostics.AddRange(refused.Select(reason => new ModelDiagnostic("patch-refused", DiagnosticSeverity.Warning, reason) { Resolution = "Make the change in the code yourself." }));
            if (generated.Count > 0)
                diagnostics.Add(new("patch-generated", DiagnosticSeverity.Information, $"RaC's own files use what the patch renames: {string.Join(", ", generated)}. rac design generate writes them again from the design.")
                    { Resolution = "Run rac design generate after the patch." });
            string? token = null;
            if (writes.Count > 0)
            {
                var digest = new StringBuilder($"{Operation}\n{unit.Plan.Id}@{code.From}\n{Rules.Version} {code.Reader}\n{workspace.Derive().Token}\n");
                foreach (var (file, text) in read) digest.Append($"read {file}={DesignWorkspace.Digest(text)}\n");
                foreach (var (_, shown, text) in writes) digest.Append($"write {shown}={(text == null ? "-" : DesignWorkspace.Digest(text))}\n");
                token = $"{Operation}:{unit.Plan.Id}@{code.From}:{DesignWorkspace.Digest(digest.ToString())[..32]}";
            }
            return new()
            {
                Status = token == null ? DesignStatus.Clean : DesignStatus.Pending,
                Diagnostics = diagnostics,
                Patched = patched,
                Left = left,
                Files = [.. writes.Select(write => new FilePreview(write.Shown, write.Text == null ? "remove" : File.Exists(write.File) ? "update" : "create"))],
                Texts = [.. writes.Where(write => !write.File.EndsWith(DesignAgreement.FileName, StringComparison.Ordinal))
                    .Select(write => (write.Shown, read.GetValueOrDefault(Path.GetRelativePath(root, write.File).Replace('\\', '/')), write.Text))],
                Token = token,
                Message = token != null ? null : left.Count > 0 ? $"Nothing can be patched: what is out of sync has no change of {code.From} that RaC makes." : "The code follows its design: nothing to patch.",
                Writes = writes
            };
        }
        finally
        {
            if (Directory.Exists(copy)) Directory.Delete(copy, recursive: true);
        }
    }

    /// <summary>Writes what a reviewed patch of another language than C# would change, as <see cref="Apply(string, string, CSharpCode, Func{TypeRef, string})"/> does for C#.</summary>
    public static ApplyResult Apply(string manifest, string proposal, ProductCode code, FilePatcher patcher) =>
        Apply(manifest, proposal, workspace => Preview(workspace, Plan(proposal)!, code, patcher), workspace => DesignInspector.Preview(workspace, Plan(proposal)!, code));

    // A change as the patcher of a language is told it, with the place of its declaration: Contracts.TypeScript/packages/contracts/src/request-payment.ts(3,12).
    private static CodeChange Change(string product, InspectionFinding finding)
    {
        var location = finding.Location!;
        var at = location.LastIndexOf('(');
        var place = location[(at + 1)..^1].Split(',');
        return new(product, location[..at], int.Parse(place[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(place[1], System.Globalization.CultureInfo.InvariantCulture), finding.Fix!);
    }

    // The files of a workspace that a patch compares, relative to it: what neither a build, a tool nor RaC wrote.
    private static IEnumerable<string> Files(string folder)
    {
        if (!Directory.Exists(folder)) yield break;
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
            var parts = relative.Split('/');
            if (parts[0] == RacFolder || parts[..^1].Any(Skipped.Contains) || parts[^1] is DesignAgreement.FileName || parts[^1] == FileWriter.RecordFile) continue;
            yield return relative;
        }
    }

    // The files that RaC generates in a workspace, as its record lists them: rac design generate writes them again.
    private static IEnumerable<string> Generated(string folder)
    {
        var record = Path.Combine(folder, FileWriter.RecordFile);
        if (!File.Exists(record)) return [];
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(record));
        return json.RootElement.TryGetProperty("generated", out var generated) && generated.ValueKind == System.Text.Json.JsonValueKind.Object
            ? [.. generated.EnumerateObject().Select(file => file.Name)] : [];
    }

    // A copy of a workspace with the tools that RaC installed in it, without its dependencies and builds.
    private static void Copy(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(from, file).Replace('\\', '/');
            var parts = relative.Split('/');
            if (parts[0] != RacFolder && parts[..^1].Any(Skipped.Contains)) continue;
            var target = Path.Combine(to, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
