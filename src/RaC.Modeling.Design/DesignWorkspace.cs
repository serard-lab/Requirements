using System.Security.Cryptography;
using System.Text;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Transformations;
using RaC.Scaffold.Files;

namespace RaC.Modeling.Design;

/// <summary>What a command found. The numbers are the exit codes of rac design, so that a build can tell them apart.</summary>
public enum DesignStatus
{
    /// <summary>The inputs give what was accepted.</summary>
    Clean = 0,
    /// <summary>The inputs give something else than what was accepted. A review and an apply are needed.</summary>
    Pending = 1,
    /// <summary>The inputs cannot be read, or an error blocks them.</summary>
    Invalid = 2,
    /// <summary>Two sides changed the same thing, or a proposal is no longer what its token names. Nothing was written.</summary>
    Conflict = 3
}

/// <summary>A file that a command would write, by its path from the root of the workspace, with / between folders.</summary>
public sealed record DesignFile(string Path, string Content);

/// <param name="Action">create, update, unchanged or remove.</param>
public sealed record FilePreview(string Path, string Action);

/// <summary>What a derivation would change, computed in memory. Nothing was written.</summary>
public sealed class Derivation
{
    public required DesignStatus Status { get; init; }
    public IReadOnlyList<ModelDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>The differences from the baseline, with who owns and who uses what changed.</summary>
    public IReadOnlyList<ImpactedChange> Changes { get; init; } = [];

    /// <summary>Whether there is no baseline yet: every element is then proposed as the first binding, and needs a review.</summary>
    public bool IsInitial { get; init; }

    /// <summary>The versions of the rules in the baseline, when they are not those of this RaC: a difference may then come from RaC and not from the model.</summary>
    public string? RulesBefore { get; init; }

    /// <summary>The derived files, as they would be under .rac/models.</summary>
    public IReadOnlyList<DesignFile> Files { get; init; } = [];

    public IReadOnlyList<FilePreview> FileChanges { get; init; } = [];

    /// <summary>Names the operation, the selection and a digest of the inputs and of what is proposed. Null when the inputs are invalid.</summary>
    public string? Token { get; init; }

    internal Baseline? Proposed { get; init; }

    /// <summary>The baseline that the files were compared with, or null when there is none yet.</summary>
    internal Baseline? Accepted { get; init; }
}

/// <param name="Written">What was created, updated or removed, baseline included.</param>
public sealed record ApplyResult(DesignStatus Status, string Message, IReadOnlyList<FilePreview> Written);

/// <summary>
/// A system workspace: models/plans.yaml, the SysML files and the libraries that it names, the baseline next to it and
/// the derived files under .rac/models. Loading and deriving read files and write none.
/// </summary>
public sealed class DesignWorkspace
{
    /// <summary>The folder of the derived files, from the root. Git ignores it, and RaC makes it again from what is committed.</summary>
    public const string Cache = ".rac/models";

    internal const string JournalFolder = ".rac/models-journal";

    /// <summary>
    /// Undoes an apply that a process left unfinished, when there is one: every file that it had touched gets its bytes
    /// back. An apply that writes inputs calls this before it reads them.
    /// </summary>
    /// <returns>The paths that were restored, from the root.</returns>
    public static IReadOnlyList<string> Recover(string manifest)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(manifest))!;
        return FileTransaction.Recover(Path.GetDirectoryName(folder) ?? folder, JournalFolder);
    }

    private DesignWorkspace(string root, string models, string manifestPath)
    {
        (Root, Models, ManifestPath) = (root, models, manifestPath);
    }

    /// <summary>The folder that holds the folder of the manifest.</summary>
    public string Root { get; }

    /// <summary>The folder of the manifest, from the root, such as models.</summary>
    public string Models { get; }

    /// <summary>The manifest, from the root, such as models/plans.yaml.</summary>
    public string ManifestPath { get; }

    public string BaselinePath => $"{Models}/baseline.json";
    public PlanManifest? Manifest { get; private set; }
    public SysmlModel? Model { get; private set; }

    /// <summary>Null when the manifest or the system has an error.</summary>
    public DesignSet? Designs { get; private set; }

    /// <summary>Those of the manifest, of the library pins, of the system, of the allocation and of the derivation.</summary>
    public IReadOnlyList<ModelDiagnostic> Diagnostics { get; private set; } = [];

    /// <summary>The SHA-256 of each input that was read, by path from the root.</summary>
    public SortedDictionary<string, string> Sources { get; } = new(StringComparer.Ordinal);

    public bool IsInvalid => Designs == null || Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>Called before each file is written. A test throws from it, as a full disk would.</summary>
    internal Action<string>? BeforeWrite { get; set; }

    /// <summary>The refinement files of the plans as they were read, by file name, such as Orders.design.uml.</summary>
    public IReadOnlyDictionary<string, UmlResource> Refinements { get; private set; } = new Dictionary<string, UmlResource>();

    /// <summary>The folder of the refinement files, from the root, such as models/design.</summary>
    public string RefinementFolder => Models.Length == 0 ? Transformations.Refinements.Folder : $"{Models}/{Transformations.Refinements.Folder}";

    /// <summary>Reads a workspace from its manifest. What is wrong in its files is a diagnostic, not an exception.</summary>
    /// <param name="proposed">
    /// Texts that stand for files of the workspace, by path from the root and with LF line ends: what the workspace would
    /// be if they were written. No file is written.
    /// </param>
    /// <exception cref="IOException">The manifest cannot be read.</exception>
    public static DesignWorkspace Load(string manifest, IReadOnlyDictionary<string, string>? proposed = null)
    {
        var file = Path.GetFullPath(manifest);
        if (!File.Exists(file)) throw new FileNotFoundException($"There is no manifest at {manifest}. A system workspace has one, such as models/plans.yaml.", file);
        var folder = Path.GetDirectoryName(file)!;
        var root = Path.GetDirectoryName(folder) ?? folder;
        var models = root == folder ? "" : Path.GetFileName(folder);
        string From(string path) => models.Length == 0 ? path : $"{models}/{path}";
        var workspace = new DesignWorkspace(root, models, From(Path.GetFileName(file)));
        var diagnostics = new List<ModelDiagnostic>();
        workspace.Diagnostics = diagnostics;

        string Read(string path)
        {
            var text = proposed != null && proposed.TryGetValue(path, out var given) ? given : File.ReadAllText(Path.Combine(root, path)).Replace("\r\n", "\n", StringComparison.Ordinal);
            workspace.Sources[path] = Digest(text);
            return text;
        }

        var (parsed, problems) = PlanManifest.Parse(workspace.ManifestPath, Read(workspace.ManifestPath));
        diagnostics.AddRange(problems);
        if (parsed == null) return workspace;
        workspace.Manifest = parsed;

        var files = new List<SourceFile>();
        foreach (var pin in parsed.Libraries)
        {
            var path = From(pin.Path);
            if (!File.Exists(Path.Combine(root, path)))
            {
                diagnostics.Add(new("library-pin", DiagnosticSeverity.Error, $"The library {path} does not exist.") { Location = pin.Location });
                continue;
            }
            var text = Read(path);
            if (workspace.Sources[path] != pin.Sha256)
                diagnostics.Add(new("library-pin", DiagnosticSeverity.Error, $"{path} is not the library that the manifest pins: its digest is {workspace.Sources[path]}.")
                {
                    Location = pin.Location,
                    Resolution = "Restore the file, or pin the new digest once the checks of scripts/Test-ModelInterchange.ps1 pass with it."
                });
            files.Add(new(path, text, IsLibrary: true));
        }

        var system = From(parsed.System);
        if (!File.Exists(Path.Combine(root, system)))
        {
            diagnostics.Add(new("manifest", DiagnosticSeverity.Error, $"The system {system} does not exist.") { Location = $"{workspace.ManifestPath}(1,1)" });
            return workspace;
        }
        // Every .sysml file of the folder of the system belongs to it: the first one only names the folder.
        var folderOfSystem = Path.GetDirectoryName(Path.Combine(root, system))!;
        var others = Directory.EnumerateFiles(folderOfSystem, "*.sysml", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Where(path => path != system && files.All(library => library.Path != path)).Order(StringComparer.Ordinal);
        foreach (var path in others.Prepend(system)) files.Add(new(path, Read(path)));

        workspace.Model = SysmlReader.Read(files);
        diagnostics.AddRange(workspace.Model.Diagnostics.Select(ModelDiagnostic.From));
        if (diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)) return workspace;

        // What each plan adds to its design: the files of models/design, and those that are proposed there.
        var refined = workspace.RefinementFolder;
        var authored = Directory.Exists(Path.Combine(root, refined))
            ? Directory.EnumerateFiles(Path.Combine(root, refined), "*" + Transformations.Refinements.Suffix).Select(path => $"{refined}/{Path.GetFileName(path)}") : [];
        var offered = (proposed?.Keys ?? []).Where(path => path.StartsWith(refined + "/", StringComparison.Ordinal) && path.EndsWith(Transformations.Refinements.Suffix, StringComparison.Ordinal));
        var refinements = new SortedDictionary<string, UmlResource>(StringComparer.Ordinal);
        foreach (var path in authored.Concat(offered).Distinct().Order(StringComparer.Ordinal))
        {
            var name = path[(refined.Length + 1)..];
            try
            {
                refinements[name] = Xmi.Read(name, Read(path));
            }
            catch (InvalidDataException error)
            {
                diagnostics.Add(new("refinement", DiagnosticSeverity.Error, error.Message) { Location = $"{path}(1,1)", Resolution = "RaC reads a refinement file that holds only the subset of UML that it writes." });
            }
        }
        workspace.Refinements = refinements;

        var derived = SysmlToUml.Derive(Allocator.Allocate(workspace.Model, parsed));
        workspace.Designs = Transformations.Refinements.Apply(derived, [.. refinements.Values], refined);
        diagnostics.AddRange(workspace.Designs.Diagnostics);
        return workspace;
    }

    /// <summary>The SHA-256 of a text, as UTF-8 with LF line ends, in lower case hexadecimal digits.</summary>
    public static string Digest(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // ---- Derive ----

    /// <summary>The derived files: one UML resource per unit, the trace as JSON and as Markdown, and the views.</summary>
    public static IReadOnlyList<DesignFile> FilesOf(DesignSet designs, string folder = Cache) =>
    [
        .. designs.Resources.Select(resource => new DesignFile($"{folder}/{resource.Name}", Xmi.Write(resource))),
        new($"{folder}/trace.json", TraceReport.Json(designs)),
        new($"{folder}/trace.md", TraceReport.Markdown(designs)),
        new($"{folder}/views/components.mmd", DesignViews.Components(designs.Resources)),
        .. designs.Resources.Select(resource => new DesignFile($"{folder}/views/{Path.GetFileNameWithoutExtension(resource.Name)}.classes.mmd", DesignViews.Classes(designs.Resources, resource))),
        .. designs.Resources.SelectMany(resource => DesignViews.Behaviors(designs.Resources, resource)).Select(view => new DesignFile($"{folder}/views/{view.Name}.mmd", view.Text))
    ];

    /// <summary>Compares what the inputs give with the baseline. Nothing is written.</summary>
    public Derivation Derive()
    {
        if (IsInvalid) return new() { Status = DesignStatus.Invalid, Diagnostics = Diagnostics };
        Baseline? baseline = null;
        var accepted = File.Exists(Path.Combine(Root, BaselinePath)) ? File.ReadAllText(Path.Combine(Root, BaselinePath)).Replace("\r\n", "\n", StringComparison.Ordinal) : null;
        try
        {
            if (accepted != null) baseline = Baseline.Read(BaselinePath, accepted);
        }
        catch (InvalidDataException error)
        {
            return new() { Status = DesignStatus.Invalid, Diagnostics = [.. Diagnostics, new("baseline", DiagnosticSeverity.Error, error.Message) { Location = $"{BaselinePath}(1,1)" }] };
        }

        var facts = DesignFacts.Of(Designs!);
        var changes = ChangeImpact.Of(baseline?.Facts ?? new(StringComparer.Ordinal), facts);
        var files = FilesOf(Designs!);
        var versions = $"{Rules.Version} {SysmlReader.Version} {Xmi.Version}";
        var removed = changes.Where(change => change.Change.Kind == UmlChangeKind.Removed).Select(change => change.Change.Element);
        var proposed = new Baseline(Rules.Version, SysmlReader.Version, Xmi.Version, new(Sources, StringComparer.Ordinal), facts,
            new((baseline?.Tombstones ?? []).Concat(removed).Where(element => !facts.ContainsKey(element)), StringComparer.Ordinal));

        var token = new StringBuilder($"derive\nall\n{versions}\nbaseline {(accepted == null ? "none" : Digest(accepted))}\n");
        foreach (var (path, digest) in Sources) token.Append($"source {path}={digest}\n");
        foreach (var line in UmlFacts.Lines(facts)) token.Append(line).Append('\n');
        foreach (var file in files) token.Append($"file {file.Path}={Digest(file.Content)}\n");

        return new()
        {
            Status = baseline == null || changes.Count > 0 ? DesignStatus.Pending : DesignStatus.Clean,
            Diagnostics = Diagnostics,
            Changes = changes,
            IsInitial = baseline == null,
            RulesBefore = baseline != null && $"{baseline.Rules} {baseline.SysmlReader} {baseline.XmiWriter}" != versions ? $"{baseline.Rules} {baseline.SysmlReader} {baseline.XmiWriter}" : null,
            Files = files,
            FileChanges = [.. files.Select(file => new FilePreview(file.Path, Action(file))), .. Stale(files).Select(path => new FilePreview(path, "remove"))],
            Token = $"derive:all:{Digest(token.ToString())[..32]}",
            Proposed = proposed,
            Accepted = baseline
        };
    }

    private string Action(DesignFile file)
    {
        var path = Path.Combine(Root, file.Path);
        return !File.Exists(path) ? "create" : File.ReadAllBytes(path).AsSpan().SequenceEqual(Encoding.UTF8.GetBytes(file.Content)) ? "unchanged" : "update";
    }

    // The files of the cache that are no longer derived, such as the resource of a plan that took another name.
    private IEnumerable<string> Stale(IReadOnlyList<DesignFile> files)
    {
        var folder = Path.Combine(Root, Cache);
        return !Directory.Exists(folder) ? [] : Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Root, path).Replace('\\', '/')).Where(path => files.All(file => file.Path != path)).Order(StringComparer.Ordinal);
    }

    /// <summary>
    /// Writes the derived files into a folder of the caller's choice, for another tool to read, with the record of what
    /// they hold (.rac-uml.json). The baseline and .rac/models are left alone.
    /// </summary>
    /// <returns>The files, by their path in the folder.</returns>
    /// <exception cref="InvalidDataException">The inputs are invalid.</exception>
    public IReadOnlyList<string> Export(string folder)
    {
        if (IsInvalid) throw new InvalidDataException("The designs cannot be exported: the inputs have errors.");
        var written = new List<string>();
        foreach (var file in FilesOf(Designs!, "."))
        {
            var path = Path.Combine(folder, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, file.Content, new UTF8Encoding(false));
            written.Add(file.Path[2..]);
        }
        // What the files hold now, so that an inspection of them tells a change of the system from a change of the files.
        File.WriteAllText(Path.Combine(folder, DesignAgreement.UmlFileName), DesignAgreement.Exported(DesignInspector.Uml, DesignFacts.Of(Designs!)).Write(), new UTF8Encoding(false));
        written.Add(DesignAgreement.UmlFileName);
        return written;
    }

    // ---- Apply ----

    /// <summary>
    /// Writes the derived files and accepts what they hold as the new baseline. A change of the designs needs the token of
    /// the preview that was reviewed. The proposal is computed again from the files as they are now: when it is not the
    /// one that the token names, nothing is written. A failure while writing gives every file its bytes back.
    /// </summary>
    /// <param name="proposal">The token of a preview, or null to make the derived files again when nothing changed.</param>
    public ApplyResult Apply(string? proposal)
    {
        var restored = FileTransaction.Recover(Root, JournalFolder);
        var derivation = Derive();
        if (derivation.Status == DesignStatus.Invalid) return new(DesignStatus.Invalid, "Nothing was written: the inputs have errors.", []);
        if (proposal == null && derivation.Status == DesignStatus.Pending)
            return new(DesignStatus.Pending, $"Nothing was written: {(derivation.IsInitial ? "there is no baseline yet" : $"{derivation.Changes.Count} changes are pending")}. Review rac design derive --diff, then give its token with --proposal.", []);
        if (proposal != null && proposal != derivation.Token)
            return new(DesignStatus.Conflict, $"Nothing was written: the proposal {proposal} is not what the files give now, which is {derivation.Token}. Review rac design derive --diff again.", []);
        // The inputs are read once more, right before the first write: an editor may have saved one in between.
        foreach (var (path, digest) in Sources)
            if (!File.Exists(Path.Combine(Root, path)) || Digest(File.ReadAllText(Path.Combine(Root, path)).Replace("\r\n", "\n", StringComparison.Ordinal)) != digest)
                return new(DesignStatus.Conflict, $"Nothing was written: {path} changed while the proposal was computed.", []);

        var written = new List<FilePreview>();
        var transaction = new FileTransaction(Root, JournalFolder) { BeforeWrite = BeforeWrite };
        try
        {
            foreach (var change in derivation.FileChanges)
            {
                if (change.Action == "remove") transaction.Delete(change.Path);
                else if (!transaction.Write(change.Path, derivation.Files.Single(file => file.Path == change.Path).Content)) continue;
                written.Add(change);
            }
            // The baseline last: until it is written, the workspace still says that the change is pending.
            if (derivation.Status == DesignStatus.Pending)
            {
                var exists = File.Exists(Path.Combine(Root, BaselinePath));
                if (transaction.Write(BaselinePath, derivation.Proposed!.Write())) written.Add(new(BaselinePath, exists ? "update" : "create"));
            }
            transaction.Commit();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            var back = transaction.Rollback();
            return new(DesignStatus.Conflict, $"Nothing was kept: {error.Message} {back.Count} files have their bytes back, and the baseline did not move.", []);
        }
        var recovered = restored.Count > 0 ? $" An earlier apply had not ended: {restored.Count} files were restored first." : "";
        return new(DesignStatus.Clean, (written.Count == 0 ? "Nothing to write: the derived files and the baseline are up to date." : $"{written.Count} files were written.") + recovered, written);
    }
}
