using System.Text;
using System.Text.RegularExpressions;
using RaC.Interchange.Sysml;
using RaC.Modeling.Transformations;
using RaC.Scaffold;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;

namespace RaC.Modeling.Design;

/// <summary>The workspace of one unit in one language: what its files would become.</summary>
/// <param name="Unit">The ID of the plan or of the shared package.</param>
/// <param name="Product">The name of its product, such as Orders.</param>
/// <param name="Directory">The folder of the workspace, from the folder that holds them all, such as Orders.CSharp.</param>
/// <param name="Changes">One per planned file, and one per file of an earlier run that is no longer planned.</param>
public sealed record GeneratedWorkspace(string Unit, string Product, string Directory, IReadOnlyList<FileChange> Changes);

/// <summary>What a generation would write, computed in memory. Nothing was written.</summary>
public sealed class Generation
{
    public required DesignStatus Status { get; init; }
    public IReadOnlyList<ModelDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>Why nothing can be generated, when the status is not about files.</summary>
    public string? Message { get; init; }

    /// <summary>The selected plan last, after the shared packages that it imports.</summary>
    public IReadOnlyList<GeneratedWorkspace> Workspaces { get; init; } = [];

    /// <summary>Names the operation, the plan and the target, and a digest of the inputs and of every planned file. Null when nothing can be generated.</summary>
    public string? Token { get; init; }

    internal IReadOnlyList<(FileWriter Writer, FilePlan Plan)> Writes { get; init; } = [];

    /// <summary>Per workspace, what the record of its agreement needs: its folder, its language, the element of each declaration and the facts of the designs.</summary>
    internal IReadOnlyList<(string Folder, string Target, ProductProjection Projection, SortedDictionary<string, SortedDictionary<string, string>> Facts)> Agreements { get; init; } = [];
}

/// <summary>
/// From the accepted designs to the workspaces of a plan in one language: the plan, and each shared package that it
/// imports as a product of its own, whose version the plan binds. Only the designs are read: no code of a product is.
/// The files of a workspace are written as rac scaffold writes them: a file of the user is never changed.
/// </summary>
public static partial class DesignGenerator
{
    private const string Operation = "generate";

    /// <summary>Whether a token of rac design is one of a generation.</summary>
    public static bool IsProposal(string token) => token.StartsWith(Operation + ":", StringComparison.Ordinal);

    /// <summary>The plan and the target that a token of a generation names, or null when it is not one.</summary>
    public static (string Plan, string Target)? Selection(string token) =>
        token.Split(':') is [Operation, var selection, _] && selection.Split('@') is [{ Length: > 0 } plan, { Length: > 0 } target] ? (plan, target) : null;

    /// <summary>Tells what the generation of a plan would write. Nothing is written.</summary>
    /// <param name="plan">The ID or the name of a plan of the manifest.</param>
    /// <param name="target">The language, which the plan must select.</param>
    /// <param name="profile">The profile of that language. It must write the product.</param>
    /// <param name="folder">The name of the workspace of a product, such as Orders.CSharp for Orders.</param>
    /// <param name="output">The folder that holds the workspaces. The root of the system workspace when null.</param>
    public static Generation Preview(DesignWorkspace workspace, string plan, string target, Profile profile, Func<string, string> folder, string? output = null)
    {
        var derivation = workspace.Derive();
        if (derivation.Status == DesignStatus.Invalid) return new() { Status = DesignStatus.Invalid, Diagnostics = derivation.Diagnostics, Message = "Nothing is generated: the inputs have errors." };
        var designs = workspace.Designs!;
        Generation Refuse(DesignStatus status, string code, string message, string? resolution = null) => new()
        {
            Status = status, Message = message,
            Diagnostics = [.. derivation.Diagnostics, new(code, DiagnosticSeverity.Error, message) { Location = $"{workspace.ManifestPath}(1,1)", Resolution = resolution }]
        };

        var unit = designs.Allocation.Plans.FirstOrDefault(candidate => candidate.Plan.Id == plan || candidate.Plan.Name == plan);
        if (unit == null)
            return Refuse(DesignStatus.Invalid, "unknown-plan", $"The manifest has no plan '{plan}'. Its plans are {string.Join(", ", designs.Allocation.Plans.Select(candidate => candidate.Plan.Name))}.");
        if (!unit.Plan.Targets.Contains(target))
            return Refuse(DesignStatus.Invalid, "target-not-selected", $"The plan {unit.Plan.Name} does not select {target}. Its targets are {string.Join(", ", unit.Plan.Targets)}.",
                $"Add {target} to the targets of {unit.Plan.Id} in the manifest, then accept the change.");
        if (!profile.WritesProduct)
            return Refuse(DesignStatus.Invalid, "profile", $"The profile {profile} writes no product, and a design has no product yet.");
        // Code is generated from what was reviewed, never from a design that nobody accepted.
        if (derivation.Status == DesignStatus.Pending)
            return new()
            {
                Status = DesignStatus.Pending, Diagnostics = derivation.Diagnostics,
                Message = derivation.IsInitial ? "Nothing is generated: the designs have no accepted baseline yet. Review rac design derive --diff, then apply it."
                    : $"Nothing is generated: the designs have {derivation.Changes.Count} changes that nobody accepted. Review rac design derive --diff, then apply it."
            };

        var diagnostics = new List<ModelDiagnostic>(derivation.Diagnostics);
        var models = new List<(string Unit, ScaffoldModel Model)>();
        var projections = new List<ProductProjection>();
        foreach (var id in unit.Imports.Select(import => import.Package.Id).Append(unit.Plan.Id))
        {
            var projection = UmlToProduct.Project(designs, id);
            diagnostics.AddRange(projection.Diagnostics);
            if (projection.Model == null) continue;
            // A shared package is the set of messages that the plans exchange: each one gets its JSON, and a test per payload.
            var model = id == unit.Plan.Id ? projection.Model
                : projection.Model with { IsMessageSet = true, Payloads = Payloads(workspace, projection.Model.Product!, diagnostics) };
            models.Add((id, model));
            projections.Add(projection);
        }
        if (diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is generated: a design gives no product." };

        var root = Path.GetFullPath(output ?? workspace.Root);
        var workspaces = new List<GeneratedWorkspace>();
        var writes = new List<(FileWriter, FilePlan)>();
        var facts = DesignFacts.Of(designs);
        var token = new StringBuilder($"{Operation}\n{unit.Plan.Id}@{target}\n{profile} {profile.Version.Generator}\n{derivation.Token}\n");
        try
        {
            foreach (var (id, model) in models)
            {
                var directory = folder(model.Product!.Name);
                var files = profile.Plan(model);
                var writer = new FileWriter(Path.Combine(root, directory), new(model.Id, $"{target}/{profile}", profile.Version.Generator));
                var changes = writer.Preview(files);
                workspaces.Add(new(id, model.Product.Name, directory, changes));
                writes.Add((writer, files));
                token.Append($"workspace {id} {directory}\n");
                foreach (var file in files.Files) token.Append($"file {file.Path} {file.Ownership} {DesignWorkspace.Digest(file.Content)}\n");
                foreach (var change in changes) token.Append($"{change.Action} {change.Path}\n");
            }
        }
        catch (InvalidDataException error)
        {
            // The folder holds the workspace of something else, or a record that cannot be read.
            return new() { Status = DesignStatus.Conflict, Diagnostics = diagnostics, Message = $"Nothing is generated: {error.Message}" };
        }

        var all = workspaces.SelectMany(generated => generated.Changes).ToArray();
        return new()
        {
            Status = all.Any(change => change.Action == FileAction.Conflict) ? DesignStatus.Conflict
                : all.Any(change => change.Action != FileAction.Preserve) ? DesignStatus.Pending : DesignStatus.Clean,
            Diagnostics = diagnostics,
            Workspaces = workspaces,
            Token = $"{Operation}:{unit.Plan.Id}@{target}:{DesignWorkspace.Digest(token.ToString())[..32]}",
            Writes = writes,
            Agreements = [.. workspaces.Zip(projections, (generated, projection) => (Path.Combine(root, generated.Directory), target, projection, facts))]
        };
    }

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z")]
    private static partial Regex PayloadName();

    /// <summary>The folder of the payloads of the messages, beside the manifest: payloads/&lt;Message&gt;/valid and invalid.</summary>
    public const string PayloadFolder = "payloads";

    /// <summary>
    /// The payloads of the messages of a shared package, in the order of the messages, then valid before invalid, then by
    /// name. A payload that <see cref="Wire.Refusal"/> judges otherwise than its folder says is an error, and is left out.
    /// </summary>
    internal static IReadOnlyList<Payload> Payloads(DesignWorkspace workspace, ProductModel product, List<ModelDiagnostic> diagnostics)
    {
        var root = Path.Combine(Path.GetDirectoryName(Path.Combine(workspace.Root, workspace.ManifestPath))!, PayloadFolder);
        var payloads = new List<Payload>();
        foreach (var message in Wire.Messages(product))
        {
            foreach (var (kind, isValid) in new[] { ("valid", true), ("invalid", false) })
            {
                var folder = Path.Combine(root, message.Name, kind);
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
                {
                    var text = File.ReadAllText(file).Trim();
                    var location = $"{Path.GetRelativePath(workspace.Root, file).Replace('\\', '/')}(1,1)";
                    if (!PayloadName().IsMatch(Path.GetFileNameWithoutExtension(file)))
                    {
                        diagnostics.Add(new("payload", DiagnosticSeverity.Error, $"The payload {message.Name}/{Path.GetFileName(file)} has a name that each language cannot make a test of.")
                        {
                            Location = location, Resolution = "Name it in lower-case words joined by -, such as attempt-as-text.json."
                        });
                        continue;
                    }
                    var refusal = Wire.Refusal(message, text);
                    if (isValid != (refusal is null))
                    {
                        diagnostics.Add(isValid
                            ? new("payload", DiagnosticSeverity.Error, $"The valid payload {message.Name}/{Path.GetFileName(file)} would be refused by every program: {refusal}.")
                            {
                                Location = location, Resolution = "Correct the payload, or move it to invalid."
                            }
                            : new("payload", DiagnosticSeverity.Error, $"The invalid payload {message.Name}/{Path.GetFileName(file)} would be accepted by every program.")
                            {
                                Location = location, Resolution = "Break the rule it is meant to test, or move it to valid."
                            });
                        continue;
                    }
                    payloads.Add(new(message.Name, Path.GetFileNameWithoutExtension(file), isValid, text, isValid ? Wire.Expected(message, text) : null));
                }
            }
        }
        return payloads;
    }

    /// <summary>
    /// Writes what a reviewed preview told. The preview is computed again from the files as they are now: when it is not
    /// the one that the token names, or when a file is in conflict, nothing is written. Every workspace is planned and
    /// compared before the first write. An interrupted run is completed by the next one, which finds the files that were
    /// written up to date.
    /// </summary>
    /// <param name="proposal">The token of the preview.</param>
    /// <param name="generation">The preview of the same selection, computed now.</param>
    public static ApplyResult Apply(string proposal, Generation generation)
    {
        if (generation.Token == null) return new(generation.Status, generation.Message ?? "Nothing was written.", []);
        if (proposal != generation.Token)
            return new(DesignStatus.Conflict, $"Nothing was written: the proposal {proposal} is not what the files give now, which is {generation.Token}. Review rac design generate --diff again.", []);
        if (generation.Status == DesignStatus.Conflict) return new(DesignStatus.Conflict, "Nothing was written: resolve the conflicts first.", []);
        var written = new List<FilePreview>();
        foreach (var (((writer, plan), workspace), agreement) in generation.Writes.Zip(generation.Workspaces).Zip(generation.Agreements))
        {
            try
            {
                writer.Apply(plan);
                if (Agree(workspace, agreement.Folder, agreement.Target, agreement.Projection, agreement.Facts) is { } record) written.Add(record);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return new(DesignStatus.Conflict, $"{workspace.Directory} is incomplete: {error.Message} Run the generation again once the cause is gone: the files that were written are kept.", written);
            }
            written.AddRange(workspace.Changes.Where(change => change.Action is FileAction.Create or FileAction.Update)
                .Select(change => new FilePreview($"{workspace.Directory}/{change.Path}", change.Action.ToString().ToLowerInvariant())));
        }
        return new(DesignStatus.Clean, written.Count == 0 ? "Nothing to write: the workspaces are up to date." : $"{written.Count} files were written.", written);
    }

    // A type whose file was created in this run is what its design gives, so its declarations agree with their elements
    // as they are now. A file that was already there is someone's: only an inspection tells what it agrees with.
    private static FilePreview? Agree(GeneratedWorkspace workspace, string folder, string target, ProductProjection projection, SortedDictionary<string, SortedDictionary<string, string>> facts)
    {
        // Each language names the file of a type its own way: OrderCoordinator.cs, order_coordinator.rs, order-coordinator.ts.
        static string Plain(string name) => name.Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).ToLowerInvariant();
        var created = workspace.Changes.Where(change => change.Action == FileAction.Create).Select(change => Plain(Path.GetFileNameWithoutExtension(change.Path))).ToHashSet(StringComparer.Ordinal);
        var files = workspace.Changes.Select(change => Plain(Path.GetFileNameWithoutExtension(change.Path))).ToHashSet(StringComparer.Ordinal);
        // A type without a file of its own is in the file of the product, such as Payments.psm1 for the classes of PowerShell.
        bool Created(string type) => files.Contains(Plain(type)) ? created.Contains(Plain(type)) : created.Contains(Plain(workspace.Product));
        var elements = projection.Symbols.Where(symbol => Created(symbol.Type)).Select(symbol => symbol.Element).Distinct().ToArray();
        if (elements.Length == 0) return null;
        var file = Path.Combine(folder, DesignAgreement.FileName);
        DesignAgreement? before;
        try
        {
            before = DesignAgreement.Read(file);
        }
        catch (InvalidDataException)
        {
            // A record that cannot be read tells nothing: the types that were created start it again.
            before = null;
        }
        var agreed = new SortedDictionary<string, SortedDictionary<string, string>>(before?.Agreed ?? [], StringComparer.Ordinal);
        foreach (var element in elements) agreed[element] = DesignAgreement.Of(facts, element);
        var content = new DesignAgreement(workspace.Unit, target, agreed).Write();
        var exists = File.Exists(file);
        if (exists && File.ReadAllText(file) == content) return null;
        File.WriteAllText(file, content, new UTF8Encoding(false));
        return new($"{workspace.Directory}/{DesignAgreement.FileName}", exists ? "update" : "create");
    }
}
