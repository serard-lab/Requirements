using System.Text;
using RaC.Interchange.CSharp;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;
using RaC.Modeling.Transformations;
using RaC.Scaffold.Files;
using RaC.Scaffold.Model;
using Facts = System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.SortedDictionary<string, string>>;

namespace RaC.Modeling.Design;

/// <summary>What an inspection reads besides the system workspace.</summary>
/// <param name="From">The side that is read, as --from names it: a language, or uml.</param>
public abstract record InspectionSource(string From)
{
    /// <summary>
    /// The subjects of ambiguous findings that someone decided are renames, as --decide &lt;subject&gt;=rename gives them,
    /// such as RequestPayment.Tries. The preview and the apply must be given the same ones: the token covers them.
    /// </summary>
    public IReadOnlySet<string> Renamed { get; init; } = new HashSet<string>(StringComparer.Ordinal);
}

/// <summary>The C# workspaces that rac design generate wrote, read from their sources. Nothing is built or run.</summary>
/// <param name="Folder">The name of the workspace of a product, such as Orders.CSharp for Orders.</param>
/// <param name="Suffix">What follows the name of a product in its project and in its namespace, such as .CSharp.</param>
/// <param name="Output">The folder that holds the workspaces. The root of the system workspace when null.</param>
public sealed record CSharpCode(Func<string, string> Folder, string Suffix, string? Output = null) : InspectionSource("csharp")
{
    /// <summary>
    /// Texts that stand in for the files on disk, by full path: a patch reads what it would write before it writes it.
    /// A null text is a file that the patch moves away.
    /// </summary>
    internal IReadOnlyDictionary<string, string?> Overlay { get; init; } = new Dictionary<string, string?>();
}

/// <summary>
/// The workspaces of another language, which that language's own parser reads: <see cref="Read"/> runs it. Nothing of
/// the product is built, loaded or run.
/// </summary>
/// <param name="From">The language, such as php.</param>
/// <param name="Folder">The name of the workspace of a product, such as Payments.PHP for Payments.</param>
/// <param name="Reader">The version of the parser and of its mapping back to the design. A change of it may change what an inspection finds.</param>
/// <param name="Read">Reads the public declarations of the workspace of one product.</param>
/// <param name="Output">The folder that holds the workspaces. The root of the system workspace when null.</param>
public sealed record ProductCode(string From, Func<string, string> Folder, string Reader, Func<CodeReading, CodeRead> Read, string? Output = null) : InspectionSource(From);

/// <summary>What <see cref="ProductCode.Read"/> reads.</summary>
/// <param name="Product">The name of the product, such as Payments.</param>
/// <param name="Workspace">The full path of its workspace.</param>
/// <param name="Shown">The workspace as locations name it, such as Payments.PHP.</param>
/// <param name="Expected">The product that the design gives now, which binds what the language does not say.</param>
/// <param name="Others">The names of the types of the products that this one may use, by product.</param>
public sealed record CodeReading(string Product, string Workspace, string Shown, ProductModel Expected, IReadOnlyDictionary<string, IReadOnlySet<string>> Others);

/// <summary>What <see cref="ProductCode.Read"/> found.</summary>
/// <param name="Sources">Each file that was read, relative to the workspace, with its text: the token of the inspection covers them.</param>
/// <param name="Errors">What the parser refuses, with its place. A product with one cannot be compared.</param>
public sealed record CodeRead(ObservedProduct Product, IReadOnlyList<(string Path, string Text)> Sources, IReadOnlyList<string> Errors);

/// <summary>UML files that another tool may have changed, such as those that rac design derive --out wrote.</summary>
/// <param name="Folder">The folder that holds a file per unit, named as the derived one: Orders.uml.</param>
public sealed record UmlFiles(string Folder) : InspectionSource(DesignInspector.Uml);

/// <summary>A change of a text of the system that a proposal asks for: these characters, and no other.</summary>
public sealed record InputEdit(string Path, int Line, int Column, string Before, string After)
{
    public override string ToString() => $"{Path}({Line},{Column}): '{Before}' becomes '{After}'";
}

/// <summary>What an inspection found and what applying it would write, computed in memory. Nothing was written.</summary>
public sealed class Inspection
{
    public required DesignStatus Status { get; init; }
    public IReadOnlyList<ModelDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>Why nothing can be inspected or applied, when the findings do not say it.</summary>
    public string? Message { get; init; }

    /// <summary>One per declaration that differs from its design: what it is, who owns it and what resolves it.</summary>
    public IReadOnlyList<InspectionFinding> Findings { get; init; } = [];

    /// <summary>The characters of the system text that the proposals change.</summary>
    public IReadOnlyList<InputEdit> Edits { get; init; } = [];

    /// <summary>What the proposals change in the designs since the accepted baseline, with who uses what changes.</summary>
    public IReadOnlyList<ImpactedChange> Changes { get; init; } = [];

    /// <summary>Every file that applying would write: inputs, derived files, records and the baseline.</summary>
    public IReadOnlyList<FilePreview> Files { get; init; } = [];

    /// <summary>Names the operation, the plan and the side, and a digest of everything that was read and is proposed. Null when there is nothing to apply.</summary>
    public string? Token { get; init; }

    internal InspectionWrites? Writes { get; init; }
}

/// <param name="Sysml">The files of the system to patch: the edits, and the text with LF line ends that they must give.</param>
/// <param name="Authored">The refinement files to write whole. RaC wrote them, or they are new.</param>
/// <param name="Derivation">What the proposed inputs derive. Null when no input changes.</param>
/// <param name="Records">The records of what the code agrees with, by the path of the file.</param>
internal sealed record InspectionWrites(IReadOnlyList<(string Path, IReadOnlyList<SysmlEdit> Edits, string Text)> Sysml, IReadOnlyList<DesignFile> Authored, Derivation? Derivation,
    IReadOnlyList<(string File, string Shown, string Content)> Records);

/// <summary>
/// The reverse direction: from code, or from a UML file that another tool changed, back to the owner of each fact
/// (§4 of PLAN.RAC.MODELING.md). The observed side is compared with the design that the inputs give now and with what
/// it last agreed with. A change that only the observed side made, and that a tested rule can take back, becomes a
/// proposal: an edit of the system text or an operation in the refinement file of the plan. Everything else is a
/// finding that names the decision. Nothing is written before a reviewed proposal is applied.
/// </summary>
public static partial class DesignInspector
{
    /// <summary>The side that --from uml names.</summary>
    public const string Uml = "uml";

    private const string Operation = "inspect";

    /// <summary>Whether a token of rac design is one of an inspection.</summary>
    public static bool IsProposal(string token) => token.StartsWith(Operation + ":", StringComparison.Ordinal);

    /// <summary>The plan and the side that a token of an inspection names, or null when it is not one.</summary>
    public static (string Plan, string From)? Selection(string token) =>
        token.Split(':') is [Operation, var selection, _] && selection.Split('@') is [{ Length: > 0 } plan, { Length: > 0 } from] ? (plan, from) : null;

    private sealed record Observed(string Unit, string Shown, ObservedProduct? Product, UmlResource? Resource, string? Folder, DesignAgreement? Record);

    /// <summary>Tells what the observed side of a plan asks of its design, and what applying that would write. Nothing is written.</summary>
    /// <param name="plan">The ID or the name of a plan of the manifest. The shared packages that it imports are inspected with it.</param>
    public static Inspection Preview(DesignWorkspace workspace, string plan, InspectionSource source)
    {
        var derivation = workspace.Derive();
        if (derivation.Status == DesignStatus.Invalid) return new() { Status = DesignStatus.Invalid, Diagnostics = derivation.Diagnostics, Message = "Nothing is inspected: the inputs have errors." };
        var designs = workspace.Designs!;
        var diagnostics = new List<ModelDiagnostic>(derivation.Diagnostics);
        Inspection Refuse(string code, string message, string? resolution = null) => new()
        {
            Status = DesignStatus.Invalid, Message = message,
            Diagnostics = [.. diagnostics, new(code, DiagnosticSeverity.Error, message) { Location = $"{workspace.ManifestPath}(1,1)", Resolution = resolution }]
        };

        // A requirements tool holds the requirements of the whole system, which no plan owns.
        if (source is ReqifFile requirements) return plan == System ? Requirements(workspace, derivation, requirements) : Refuse("unknown-plan", $"A ReqIF file is inspected for the whole system: its plan is {System}, not {plan}.");
        var unit = designs.Allocation.Plans.FirstOrDefault(candidate => candidate.Plan.Id == plan || candidate.Plan.Name == plan);
        if (unit == null) return Refuse("unknown-plan", $"The manifest has no plan '{plan}'. Its plans are {string.Join(", ", designs.Allocation.Plans.Select(candidate => candidate.Plan.Name))}.");
        if (source is not UmlFiles && !unit.Plan.Targets.Contains(source.From))
            return Refuse("target-not-selected", $"The plan {unit.Plan.Name} does not select {source.From}. Its targets are {string.Join(", ", unit.Plan.Targets)}.");
        string[] scope = [.. unit.Imports.Select(import => import.Package.Id), unit.Plan.Id];
        var digest = new StringBuilder($"{Operation}\n{unit.Plan.Id}@{source.From}\n{Rules.Version} {(source is ProductCode other ? other.Reader : CSharpSourceReader.Version)}\n{derivation.Token}\n");
        foreach (var subject in source.Renamed.Order(StringComparer.Ordinal)) digest.Append($"decide {subject}=rename\n");
        if (source.Renamed.Count > 0 && source is not (CSharpCode or ProductCode)) return Refuse("decision", "--decide is for an inspection of code: a UML file names its elements by ID, so a rename there is never ambiguous.");

        // ---- The observed side ----

        var observed = new List<Observed>();
        DesignAgreement? exported = null;
        if (source is CSharpCode or ProductCode)
        {
            var code = source as CSharpCode;
            var foreign = source as ProductCode;
            var root = Path.GetFullPath(code?.Output ?? foreign?.Output ?? workspace.Root);
            var names = new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal);
            foreach (var id in scope)
            {
                var projection = UmlToProduct.Project(designs, id);
                diagnostics.AddRange(projection.Diagnostics);
                if (projection.Model?.Product is not { } product) continue;
                var directory = code?.Folder(product.Name) ?? foreign!.Folder(product.Name);
                var project = code == null ? Path.Combine(root, directory) : Path.Combine(root, directory, product.Name + code.Suffix);
                if (!Directory.Exists(project))
                {
                    if (id == unit.Plan.Id)
                        return Refuse("no-workspace", $"{unit.Plan.Name} has no {source.From} workspace at {Path.Combine(root, directory)}: there is no code to inspect.", "rac design generate writes it.");
                    // A package that was never generated here is read as its design gives it.
                    names[product.Name] = product.Types.Select(type => type.Name).ToHashSet(StringComparer.Ordinal);
                    diagnostics.Add(new("not-inspected", DiagnosticSeverity.Information, $"{product.Name} has no {source.From} workspace at {Path.Combine(root, directory)}: it is not inspected."));
                    continue;
                }
                ObservedProduct seen;
                if (code != null)
                {
                    var sources = new List<CSharpSource>();
                    var files = Directory.EnumerateFiles(project, "*.cs", SearchOption.AllDirectories).Select(Path.GetFullPath)
                        .Concat(code.Overlay.Keys.Where(file => file.StartsWith(Path.GetFullPath(project) + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
                        .Distinct(StringComparer.Ordinal).Where(file => !code.Overlay.TryGetValue(file, out var moved) || moved != null);
                    foreach (var file in files.Order(StringComparer.Ordinal))
                    {
                        var relative = Path.GetRelativePath(project, file).Replace('\\', '/');
                        // What a build wrote is not what someone wrote, and RaC's .g.cs files, such as the JSON codec of a
                        // shared package, are not part of the design.
                        if (relative.Split('/')[..^1].Any(folder => folder is "bin" or "obj") || relative.EndsWith(".g.cs", StringComparison.Ordinal)) continue;
                        var text = (code.Overlay.GetValueOrDefault(file) ?? File.ReadAllText(file)).Replace("\r\n", "\n", StringComparison.Ordinal);
                        sources.Add(new($"{directory}/{product.Name}{code.Suffix}/{relative}", text));
                        digest.Append($"observed {sources[^1].Path}={DesignWorkspace.Digest(text)}\n");
                    }
                    var read = CSharpSourceReader.Read(product.Name, product.Name + code.Suffix, sources, new Dictionary<string, IReadOnlySet<string>>(names), code.Suffix);
                    diagnostics.AddRange(read.Errors.Select(error => new ModelDiagnostic("source", DiagnosticSeverity.Error, error) { Plans = [id], Resolution = "The file must be C# that the parser reads before it is compared." }));
                    seen = new(read.Model, read.Locations, [.. read.Unread.Select(unread => (unread.Location, unread.Subject, unread.Reason))]);
                }
                else
                {
                    var read = foreign!.Read(new(product.Name, project, directory, product, new Dictionary<string, IReadOnlySet<string>>(names)));
                    // A decided rename reads the code again, against the design as the rename makes it: what the language
                    // does not say, such as whether a TypeScript number is an integer, comes from the member that it replaces.
                    if (Decided(product, read.Product.Model, source.Renamed) is { } decided)
                        read = foreign.Read(new(product.Name, project, directory, decided, new Dictionary<string, IReadOnlySet<string>>(names)));
                    foreach (var (path, text) in read.Sources.OrderBy(file => file.Path, StringComparer.Ordinal))
                        digest.Append($"observed {directory}/{path}={DesignWorkspace.Digest(text.Replace("\r\n", "\n", StringComparison.Ordinal))}\n");
                    diagnostics.AddRange(read.Errors.Select(error => new ModelDiagnostic("source", DiagnosticSeverity.Error, error) { Plans = [id], Resolution = $"The file must be {source.From} that its parser reads before it is compared." }));
                    seen = read.Product;
                }
                names[product.Name] = seen.Model.Types.Select(type => type.Name).ToHashSet(StringComparer.Ordinal);
                DesignAgreement? record = null;
                try
                {
                    record = DesignAgreement.Read(Path.Combine(root, directory, DesignAgreement.FileName));
                }
                catch (InvalidDataException error)
                {
                    diagnostics.Add(new("record", DiagnosticSeverity.Error, error.Message) { Plans = [id], Resolution = "Restore the file from the repository, or delete it: the next applied inspection writes it again." });
                }
                if (record != null) digest.Append($"record {directory}={DesignWorkspace.Digest(record.Write())}\n");
                observed.Add(new(id, directory, seen, null, Path.Combine(root, directory), record));
            }
        }
        else if (source is UmlFiles files)
        {
            var recordFile = Path.Combine(Path.GetFullPath(files.Folder), DesignAgreement.UmlFileName);
            try
            {
                exported = DesignAgreement.Read(recordFile);
            }
            catch (InvalidDataException error)
            {
                diagnostics.Add(new("record", DiagnosticSeverity.Error, error.Message) { Location = $"{recordFile}(1,1)", Resolution = "Restore the file that rac design derive --out wrote, or delete it: the files are then compared with the accepted baseline alone." });
            }
            if (exported != null) digest.Append($"record {DesignAgreement.UmlFileName}={DesignWorkspace.Digest(exported.Write())}\n");
            foreach (var id in scope)
            {
                var resource = designs.Resource(id)!;
                var file = Path.Combine(Path.GetFullPath(files.Folder), resource.Name);
                if (!File.Exists(file))
                {
                    if (id == unit.Plan.Id) return Refuse("no-file", $"There is no {resource.Name} in {files.Folder}: there is no UML file of {unit.Plan.Name} to inspect.", "rac design derive --out writes the files that another tool can change.");
                    continue;
                }
                var text = File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal);
                digest.Append($"observed {resource.Name}={DesignWorkspace.Digest(text)}\n");
                try
                {
                    observed.Add(new(id, file, null, Xmi.Read(resource.Name, text), null, null));
                }
                catch (InvalidDataException error)
                {
                    diagnostics.Add(new("uml-file", DiagnosticSeverity.Error, error.Message) { Location = $"{file}(1,1)", Plans = [id], Resolution = "RaC reads back the subset of UML that it writes. What else the tool added must be removed first." });
                }
            }
        }
        else throw new ArgumentException($"RaC inspects code, {Uml} and {Reqif}, not {source.From}.");
        if (diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is inspected: what was read has errors." };

        // ---- Three sides: what was agreed, what the owner has now, what is observed ----

        var current = DesignFacts.Of(designs);
        var agreed = Copy(derivation.Accepted?.Facts ?? current);
        foreach (var each in observed) each.Record?.Over(agreed);
        // What the UML files held when RaC wrote them: a change that only the system made since then is not a proposal to undo it.
        exported?.Over(agreed);

        (List<UmlProposal> Proposals, List<InspectionFinding> Findings) Compare(DesignSet set)
        {
            var (proposals, findings) = (new List<UmlProposal>(), new List<InspectionFinding>());
            var projections = scope.Select(id => UmlToProduct.Project(set, id)).Where(projection => projection.Model?.Product != null).ToDictionary(projection => projection.Model!.Product!.Name, StringComparer.Ordinal);
            foreach (var each in observed)
            {
                (IReadOnlyList<UmlProposal> Proposals, IReadOnlyList<InspectionFinding> Findings) found;
                if (each.Product != null && UmlToProduct.Project(set, each.Unit) is { Model: not null } expected) found = ProductComparison.Compare(each.Unit, expected, each.Product, projections, set, agreed, source.Renamed);
                else if (each.Resource != null && set.Resource(each.Unit) is { } design) found = UmlComparison.Compare(each.Unit, design, each.Resource, each.Shown);
                else continue;
                proposals.AddRange(found.Proposals);
                findings.AddRange(found.Findings);
            }
            return (proposals, findings);
        }

        var (asked, differences) = Compare(designs);
        // A decision that no ambiguous finding asks for is a mistake of the caller: nothing is guessed from it.
        foreach (var subject in source.Renamed.Where(subject => asked.All(proposal => proposal is not RenameProposal || proposal.Subject != subject)).Order(StringComparer.Ordinal))
            diagnostics.Add(new("decision", DiagnosticSeverity.Error, $"No ambiguous finding of one gone member and one new member is about {subject}: --decide {subject}=rename decides nothing.")
                { Resolution = "Give the subject of an ambiguous finding, as rac design inspect shows it." });
        if (diagnostics.Any(diagnostic => diagnostic.Code == "decision")) return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is inspected: a decision does not apply." };
        var routing = DesignRouter.Route(designs, agreed, asked, workspace.RefinementFolder);
        var findings = differences.Concat(routing.Findings).ToList();
        var conflict = findings.Any(finding => finding.Kind == FindingKind.Conflict);
        var pending = derivation.Status == DesignStatus.Pending;
        string? message = null;

        // ---- The inputs that the proposals give ----

        DesignWorkspace? proposed = null;
        var sysml = new List<(string Path, IReadOnlyList<SysmlEdit> Edits, string Text)>();
        var authored = new List<DesignFile>();
        var operations = routing.Operations.ToList();
        var types = routing.Types.ToList();
        var refined = operations.Count + types.Count;
        if (routing.Edits.Count + refined > 0 && conflict)
            message = "Nothing can be applied: a conflict blocks every write. Resolve it, then inspect again.";
        else if (routing.Edits.Count + refined > 0 && pending)
            message = derivation.IsInitial ? "Nothing can be applied: the designs have no accepted baseline yet. Review rac design derive --diff and apply it, then inspect again."
                : $"Nothing can be applied: the designs have {derivation.Changes.Count} changes that nobody accepted. Review rac design derive --diff and apply it, then inspect again.";
        else if (routing.Edits.Count + refined > 0)
        {
            // A refinement file that RaC would not write the same way holds something of its author: it is not rewritten.
            foreach (var path in operations.Select(operation => Refined(operation.Plan)).Concat(types.Select(type => Refined(type.Plan))).Distinct().ToArray())
            {
                var name = path[(path.LastIndexOf('/') + 1)..];
                if (!workspace.Refinements.TryGetValue(name, out var existing) || Xmi.Write(existing) == File.ReadAllText(Path.Combine(workspace.Root, path)).Replace("\r\n", "\n", StringComparison.Ordinal)) continue;
                operations.RemoveAll(operation => Refined(operation.Plan) == path);
                types.RemoveAll(type => Refined(type.Plan) == path);
                for (var index = 0; index < findings.Count; index++)
                    if (findings[index] is { Kind: FindingKind.Proposal, Owner: { } owner } finding && owner == path)
                        findings[index] = finding with
                        {
                            Kind = FindingKind.Unmapped, Rule = null, Resolution = $"Add it to {path} yourself.",
                            Message = finding.Message + $" RaC did not write {path} as it is now, so writing it there would rewrite the rest of the file: it is left as it is."
                        };
            }

            IReadOnlyDictionary<string, string> Inputs(bool qualified)
            {
                var texts = new Dictionary<string, string>(StringComparer.Ordinal);
                sysml = [];
                authored = [];
                foreach (var file in routing.Edits.SelectMany(edit => qualified ? edit.Qualified : edit.Short).Distinct().GroupBy(edit => edit.Span.File))
                {
                    var text = SysmlEdits.Apply(workspace.Model!.Files.First(candidate => candidate.Path == file.Key), file);
                    sysml.Add((file.Key, [.. file], text));
                    texts[file.Key] = text;
                }
                foreach (var plan in operations.Select(operation => operation.Plan).Concat(types.Select(type => type.Plan)).Distinct().ToArray())
                {
                    var owner = designs.Allocation.Plans.First(candidate => candidate.Plan.Id == plan).Plan;
                    var resource = workspace.Refinements.GetValueOrDefault(Transformations.Refinements.FileOf(owner.Name));
                    // The types first: the operations may take or give them.
                    foreach (var (_, type) in types.Where(type => type.Plan == plan)) resource = Transformations.Refinements.With(resource, (owner.Id, owner.Name), type);
                    foreach (var (_, component, operation) in operations.Where(operation => operation.Plan == plan))
                        resource = Transformations.Refinements.With(resource, (owner.Id, owner.Name, DesignSet.FileOf(owner.Name)), component, operation);
                    authored.Add(new(Refined(plan), Xmi.Write(resource!)));
                    texts[authored[^1].Path] = authored[^1].Content;
                }
                return texts;
            }

            if (routing.Edits.Count + operations.Count + types.Count > 0)
            {
                var manifest = Path.Combine(workspace.Root, workspace.ManifestPath);
                try
                {
                    proposed = DesignWorkspace.Load(manifest, Inputs(qualified: false));
                    // The short name of a type is not always in scope where the feature is written.
                    if (proposed.IsInvalid && routing.Edits.Any(edit => !edit.Short.SequenceEqual(edit.Qualified))) proposed = DesignWorkspace.Load(manifest, Inputs(qualified: true));
                }
                catch (InvalidDataException error)
                {
                    diagnostics.Add(new("proposal-invalid", DiagnosticSeverity.Error, $"Two proposals change the same text of the system: {error.Message}") { Resolution = "Apply one change at a time." });
                    return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Findings = findings, Message = "Nothing is proposed." };
                }
                if (proposed.IsInvalid)
                {
                    diagnostics.AddRange(proposed.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && !diagnostics.Contains(diagnostic)));
                    diagnostics.Add(new("proposal-invalid", DiagnosticSeverity.Error, "The system that the proposals give has errors, which are listed above. Nothing is proposed.")
                        { Resolution = "Make the change in the system yourself, where the rule cannot." });
                    return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Findings = findings, Message = "Nothing is proposed." };
                }
                // A change that the designs do not show once they are derived again was not taken back: it is not written.
                var given = DesignFacts.Of(proposed.Designs!);
                foreach (var lost in routing.Expectations.Where(expectation => findings.Contains(expectation.Finding) && !expectation.Holds(given)))
                    diagnostics.Add(new("proposal-lost", DiagnosticSeverity.Error, $"{lost.Finding.Subject}: the designs that the proposed inputs give do not show the change ({lost.Description}). Nothing is proposed.")
                        { Rule = lost.Finding.Rule, Resolution = "Make the change in the system yourself, where the rule cannot." });
                if (diagnostics.Any(diagnostic => diagnostic.Code == "proposal-lost")) return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Findings = findings, Message = "Nothing is proposed." };
                // A message whose field changes must still accept its valid payloads and refuse its invalid ones, or rac
                // design generate refuses its package. The payloads are the system's: the review is told which ones to correct.
                foreach (var import in unit.Imports)
                {
                    var before = PayloadJudgments(workspace, designs, import.Package.Id);
                    foreach (var judged in PayloadJudgments(workspace, proposed.Designs!, import.Package.Id).Where(judged => !before.Contains(judged)))
                        diagnostics.Add(judged with
                        {
                            Severity = DiagnosticSeverity.Warning, Plans = [import.Package.Id],
                            Message = $"Once this proposal is applied: {judged.Message}",
                            Resolution = $"{judged.Resolution} rac design generate refuses {import.Package.Name} until the payload agrees with its message."
                        });
                }
            }
        }
        string Refined(string owner) => $"{workspace.RefinementFolder}/{Transformations.Refinements.FileOf(designs.Allocation.Plans.First(candidate => candidate.Plan.Id == owner).Plan.Name)}";

        var after = proposed?.Derive();
        var changes = after?.Changes ?? [];
        var set = proposed?.Designs ?? designs;

        // Who else each proposal concerns. The selection of a plan never shortens the list.
        for (var index = 0; index < findings.Count; index++)
            if (findings[index] is { Kind: FindingKind.Proposal, Element: { } element } finding)
                findings[index] = finding with
                {
                    Impact = DesignRouter.Impact(set, set.Resources.First(resource => resource.Name == element[..element.LastIndexOf('#')]).Root.Id,
                        changes.Where(change => change.Change.Element == element).SelectMany(change => change.Consumers))
                };

        // ---- What the code agrees with, once the proposals are applied ----

        var records = new List<(string File, string Shown, string Content)>();
        if (!conflict && !pending && observed.Any(each => each.Product != null))
        {
            var facts = DesignFacts.Of(set);
            var (left, remaining) = Compare(set);
            var disagreeing = left.Select(proposal => proposal.Element).Concat(remaining.Select(finding => finding.Element).OfType<string>()).ToHashSet(StringComparer.Ordinal);
            foreach (var each in observed.Where(each => each.Product != null))
            {
                var content = DesignAgreement.Next(each.Unit, source.From, each.Record, UmlToProduct.Project(set, each.Unit), facts, disagreeing).Write();
                if (each.Record?.Write() != content) records.Add((Path.Combine(each.Folder!, DesignAgreement.FileName), $"{each.Shown}/{DesignAgreement.FileName}", content));
            }
        }
        else if (!conflict && !pending && exported != null && source is UmlFiles folder)
        {
            var (left, remaining) = Compare(set);
            var disagreeing = left.Select(proposal => proposal.Element).Concat(remaining.Select(finding => finding.Element).OfType<string>()).ToHashSet(StringComparer.Ordinal);
            var content = DesignAgreement.NextFiles(exported, [.. observed.Select(each => each.Resource!.Name)], DesignFacts.Of(set), disagreeing).Write();
            if (exported.Write() != content) records.Add((Path.Combine(Path.GetFullPath(folder.Folder), DesignAgreement.UmlFileName), DesignAgreement.UmlFileName, content));
        }

        // ---- The proposal ----

        var written = new List<FilePreview>();
        written.AddRange(sysml.Select(file => new FilePreview(file.Path, "update")));
        written.AddRange(authored.Select(file => new FilePreview(file.Path, File.Exists(Path.Combine(workspace.Root, file.Path)) ? "update" : "create")));
        written.AddRange((after?.FileChanges ?? []).Where(change => change.Action != "unchanged"));
        if (after?.Status == DesignStatus.Pending) written.Add(new(workspace.BaselinePath, "update"));
        written.AddRange(records.Select(record => new FilePreview(record.Shown, File.Exists(record.File) ? "update" : "create")));

        string? token = null;
        if (written.Count > 0)
        {
            foreach (var finding in findings) digest.Append($"finding {finding}\n");
            foreach (var file in sysml) digest.Append($"input {file.Path}={DesignWorkspace.Digest(file.Text)}\n");
            foreach (var file in authored) digest.Append($"input {file.Path}={DesignWorkspace.Digest(file.Content)}\n");
            digest.Append($"derive {after?.Token}\n");
            foreach (var record in records) digest.Append($"record {record.Shown}={DesignWorkspace.Digest(record.Content)}\n");
            token = $"{Operation}:{unit.Plan.Id}@{source.From}:{DesignWorkspace.Digest(digest.ToString())[..32]}";
        }

        return new()
        {
            Status = conflict ? DesignStatus.Conflict : findings.Count > 0 || token != null ? DesignStatus.Pending : DesignStatus.Clean,
            Diagnostics = diagnostics,
            Message = message,
            Findings = findings,
            Edits = [.. sysml.SelectMany(file => file.Edits.OrderBy(edit => edit.Span.Start).Select(edit => new InputEdit(file.Path, edit.Span.Line, edit.Span.Column,
                workspace.Model!.Files.First(candidate => candidate.Path == file.Path).Text.Substring(edit.Span.Start, edit.Span.Length), edit.Text)))],
            Changes = changes,
            Files = written,
            Token = token,
            Writes = token == null ? null : new(sysml, authored, after, records)
        };
    }

    /// <summary>What generation says of the payloads of a shared package, with the given designs.</summary>
    private static List<ModelDiagnostic> PayloadJudgments(DesignWorkspace workspace, DesignSet designs, string package)
    {
        var judgments = new List<ModelDiagnostic>();
        if (UmlToProduct.Project(designs, package).Model?.Product is { } product) DesignGenerator.Payloads(workspace, product, judgments);
        return judgments;
    }

    /// <summary>
    /// The design of a product as the renames that someone decided make it, or null when no decision is about it: the one
    /// field or property that the code no longer has takes the name of the one that is new, as ProductComparison pairs them.
    /// </summary>
    private static ProductModel? Decided(ProductModel expected, ProductModel read, IReadOnlySet<string> renamed)
    {
        if (renamed.Count == 0) return null;
        var changed = false;
        (string Gone, string New)? Pair(string type, IReadOnlyList<string> wanted, IReadOnlyList<string> found)
        {
            var missing = wanted.Except(found).ToList();
            var extra = found.Except(wanted).ToList();
            if (missing.Count != 1 || extra.Count != 1 || !renamed.Contains($"{type}.{extra[0]}")) return null;
            changed = true;
            return (missing[0], extra[0]);
        }
        var types = expected.Types.Select(type =>
        {
            if (read.Types.FirstOrDefault(candidate => candidate.Name == type.Name) is not { } found) return type;
            if (Pair(type.Name, [.. type.Fields.Select(field => field.Name)], [.. found.Fields.Select(field => field.Name)]) is { } fields)
                type = type with { Fields = [.. type.Fields.Select(field => field.Name == fields.Gone ? field with { Name = fields.New } : field)] };
            if (Pair(type.Name, [.. type.Properties.Select(property => property.Name)], [.. found.Properties.Select(property => property.Name)]) is { } properties)
                type = type with { Properties = [.. type.Properties.Select(property => property.Name == properties.Gone ? property with { Name = properties.New } : property)] };
            return type;
        }).ToList();
        return changed ? expected with { Types = types } : null;
    }

    private static Facts Copy(Facts facts) => new(facts.ToDictionary(pair => pair.Key, pair => new SortedDictionary<string, string>(pair.Value, StringComparer.Ordinal)), StringComparer.Ordinal);

    /// <summary>
    /// Writes what a reviewed inspection proposed: the edits of the system text, the refinement file, the derived files,
    /// the records of what the code agrees with, and the baseline last. An apply that did not end is undone first. The
    /// inspection is then computed again from the files as they are: when it is not the one that the token names, or
    /// when a conflict stands, nothing is written. A failure while writing gives every file its bytes back.
    /// </summary>
    /// <param name="proposal">The token of the preview that was reviewed.</param>
    /// <param name="source">The same side as the preview read.</param>
    public static ApplyResult Apply(string manifest, string proposal, InspectionSource source) => Apply(manifest, proposal, source, null);

    internal static ApplyResult Apply(string manifest, string proposal, InspectionSource source, Action<string>? beforeWrite)
    {
        if (Selection(proposal) is not (var plan, var from) || from != source.From) throw new ArgumentException($"'{proposal}' is not a token of rac design inspect --from {source.From}.");
        var restored = DesignWorkspace.Recover(manifest);
        var workspace = DesignWorkspace.Load(manifest);
        var inspection = Preview(workspace, plan, source);
        if (inspection.Status == DesignStatus.Invalid) return new(DesignStatus.Invalid, inspection.Message ?? "Nothing was written: the inputs have errors.", []);
        if (inspection.Status == DesignStatus.Conflict) return new(DesignStatus.Conflict, "Nothing was written: a conflict blocks every write. Resolve it, then inspect again.", []);
        if (inspection.Token != proposal || inspection.Writes is not { } writes)
            return new(DesignStatus.Conflict, $"Nothing was written: the proposal {proposal} is not what the files give now{(inspection.Token == null ? ", which is nothing to apply" : $", which is {inspection.Token}")}. " +
                "Review rac design inspect --diff again.", []);
        // The inputs are read once more, right before the first write: an editor may have saved one in between.
        foreach (var (path, digest) in workspace.Sources)
            if (!File.Exists(Path.Combine(workspace.Root, path)) || DesignWorkspace.Digest(File.ReadAllText(Path.Combine(workspace.Root, path)).Replace("\r\n", "\n", StringComparison.Ordinal)) != digest)
                return new(DesignStatus.Conflict, $"Nothing was written: {path} changed while the proposal was computed.", []);

        // The bytes of each patched file, before the first write. Only the edited characters differ from the bytes on disk.
        var patched = new List<(string Path, byte[] Bytes)>();
        foreach (var (path, edits, text) in writes.Sysml)
        {
            if (Patch(File.ReadAllBytes(Path.Combine(workspace.Root, path)), edits) is not (var bytes, var normalized) || normalized != text)
                return new(DesignStatus.Conflict, $"Nothing was written: {path} cannot be patched in place, since it is not UTF-8 text as RaC read it. Make the change yourself: {string.Join("; ", inspection.Edits.Where(edit => edit.Path == path))}.", []);
            patched.Add((path, bytes));
        }

        var written = new List<FilePreview>();
        var transaction = new FileTransaction(workspace.Root, DesignWorkspace.JournalFolder) { BeforeWrite = beforeWrite };
        try
        {
            foreach (var (path, bytes) in patched)
                if (transaction.Write(path, bytes)) written.Add(new(path, "update"));
            foreach (var file in writes.Authored)
            {
                var exists = File.Exists(Path.Combine(workspace.Root, file.Path));
                if (transaction.Write(file.Path, file.Content)) written.Add(new(file.Path, exists ? "update" : "create"));
            }
            foreach (var change in writes.Derivation?.FileChanges ?? [])
            {
                if (change.Action == "remove") transaction.Delete(change.Path);
                else if (!transaction.Write(change.Path, writes.Derivation!.Files.Single(file => file.Path == change.Path).Content)) continue;
                written.Add(change);
            }
            foreach (var (file, shown, content) in writes.Records)
            {
                var exists = File.Exists(file);
                if (transaction.Write(file, content)) written.Add(new(shown, exists ? "update" : "create"));
            }
            // The baseline last: until it is written, the workspace still says that the change is pending.
            if (writes.Derivation is { Status: DesignStatus.Pending } derivation && transaction.Write(workspace.BaselinePath, derivation.Proposed!.Write())) written.Add(new(workspace.BaselinePath, "update"));
            transaction.Commit();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            var back = transaction.Rollback();
            return new(DesignStatus.Conflict, $"Nothing was kept: {error.Message} {back.Count} files have their bytes back, and the baseline did not move.", []);
        }
        var recovered = restored.Count > 0 ? $" An earlier apply had not ended: {restored.Count} files were restored first." : "";
        return new(DesignStatus.Clean, $"{written.Count} files were written.{recovered}", written);
    }

    /// <summary>
    /// The bytes of a file with edits applied, where the edits were computed in its text with LF line ends. Every other
    /// byte stays: the line ends of the author and a byte order mark are kept. Null when the bytes are not UTF-8.
    /// </summary>
    /// <returns>The bytes, and their text with LF line ends, to compare with what was previewed.</returns>
    internal static (byte[] Bytes, string Normalized)? Patch(byte[] bytes, IReadOnlyList<SysmlEdit> edits) =>
        TextPatch.Apply(bytes, edits.Select(edit => new TextEdit(edit.Span.Start, edit.Span.Length, edit.Text)), normalized: true);
}
