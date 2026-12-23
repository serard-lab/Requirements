using System.Security.Cryptography;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using RaC.Frontend.Edits;
using RaC.Graph;
using RaC.Interchange.ReqIF;
using RaC.Scaffold.Files;

namespace RaC.Frontend.Exchange;

/// <summary>What a command found. The numbers are the exit codes of rac reqif, the same as those of rac design.</summary>
public enum ExchangeStatus { Clean = 0, Pending = 1, Invalid = 2, Conflict = 3 }

public enum ExchangeFindingKind
{
    /// <summary>Only the file changed it since it was agreed, and a tested rule writes it in the source.</summary>
    Proposal,
    /// <summary>Only the source changed it since: exporting again brings the file up to date.</summary>
    OutOfSync,
    /// <summary>Both changed it, each its own way. Nothing is written while it stands.</summary>
    Conflict,
    /// <summary>No rule writes it: someone decides, and the finding says where.</summary>
    Unmapped
}

/// <param name="Subject">The ID of the object, and the field after a dot, such as SAGA:REQ-006.priority.</param>
public sealed record ExchangeFinding(ExchangeFindingKind Kind, string Subject, string Message)
{
    /// <summary>The rule that writes a proposal, with its version, such as reqif-text@1.0.0.</summary>
    public string? Rule { get; init; }

    public string? Resolution { get; init; }

    /// <summary>Where the source declares the object, as file(line,column) from the root of the workspace.</summary>
    public string? Location { get; init; }

    public string KindName => Kind == ExchangeFindingKind.OutOfSync ? "out-of-sync" : Kind.ToString().ToLowerInvariant();

    public override string ToString() => $"{(Location == null ? "" : $"{Location}: ")}{KindName}: {Subject}: {Message}{(Resolution == null ? "" : $" {Resolution}")}";
}

/// <param name="Severity">error, warning or information.</param>
public sealed record ExchangeDiagnostic(string Code, string Severity, string Message, string? Location = null)
{
    public override string ToString() => $"{(Location == null ? "" : $"{Location}: ")}{Severity}: {Code}: {Message}";
}

/// <summary>A change of a source that a proposal asks for: these characters, and no other.</summary>
/// <param name="Line">From 1.</param>
/// <param name="Column">From 1.</param>
public sealed record SourceEdit(string Path, int Line, int Column, string Before, string After)
{
    public override string ToString() => $"{Path}({Line},{Column}): '{Before}' becomes '{After}'";
}

/// <summary>A file that a command writes, from the root of the workspace, and create, update or unchanged.</summary>
public sealed record ExchangeFile(string Path, string Action);

/// <summary>What an inspection found and what applying it would write. Nothing was written.</summary>
public sealed class SpecificationInspection
{
    public required ExchangeStatus Status { get; init; }
    public IReadOnlyList<ExchangeDiagnostic> Diagnostics { get; init; } = [];
    public string? Message { get; init; }
    public IReadOnlyList<ExchangeFinding> Findings { get; init; } = [];
    public IReadOnlyList<SourceEdit> Edits { get; init; } = [];
    public IReadOnlyList<ExchangeFile> Files { get; init; } = [];

    /// <summary>reqif:SPEC: and a digest of what was read and what is proposed. Null when there is nothing to apply.</summary>
    public string? Token { get; init; }

    internal IReadOnlyList<SourceChange> Sources { get; init; } = [];
    internal (string Path, string Content)? Record { get; init; }
}

public sealed record ExchangeResult(ExchangeStatus Status, string Message, IReadOnlyList<ExchangeFile> Written);

// A source as it was read, as the proposals give it, and the changes between them, by the offsets of the text as it was read.
internal sealed record SourceChange(string Path, string Before, string After, IReadOnlyList<TextChange> Changes);

/// <summary>
/// The requirements of a C# specification as ReqIF: rac reqif export writes them, with what verifies and what satisfies
/// them, and records what the file and the sources agree on in .rac-reqif.json beside the project of the specification.
/// rac reqif inspect compares a file that a requirements tool changed three ways, with that record and with the sources
/// as they are, and proposes what a tested rule writes back: a string literal, the member of an enumeration, a relation
/// of the base list. Everything else is a finding that names the decision. Nothing is built, and nothing is run.
/// </summary>
public static class SpecificationExchange
{
    public const string Origin = "csharp";
    private const string Operation = "reqif";

    /// <summary>The journal of an apply that did not end, from the root of the workspace.</summary>
    public const string JournalFolder = ".rac/reqif-journal";

    public const string NameRule = "reqif-name", TextRule = "reqif-text", ClassificationRule = "reqif-classification", RelationRule = "reqif-relation";

    /// <summary>A rule with the version of the profile, such as reqif-text@1.0.0.</summary>
    public static string Named(string rule) => $"{rule}@{ReqifProfile.Version}";

    /// <summary>Whether a token is one of rac reqif inspect, and the specification that it names.</summary>
    public static string? SpecOf(string token) => token.Split(':') is [Operation, { Length: > 0 } spec, _] ? spec : null;

    /// <summary>Undoes an apply that a process left unfinished, before the sources are read. Returns the paths that were restored.</summary>
    public static IReadOnlyList<string> Recover(string root) => FileTransaction.Recover(root, JournalFolder);

    /// <summary>The relations of a requirement document: those that a base list declares and that the diagram edits too.</summary>
    public static IReadOnlySet<string> Relations { get; } = EditRules.All.Select(rule => rule.Relation).ToHashSet(StringComparer.Ordinal);

    // ---- The document ----

    /// <summary>
    /// The requirements, the criteria and the features of a specification with their fields, and what the relations of
    /// a requirement or a criterion name besides: an artefact, a toggle, a risk of the specification. The relations
    /// between two of these are in it; those that end outside the specification are not.
    /// </summary>
    public static RequirementDocument Document(StaticModel model, IReadOnlyList<ConceptFields> concepts, string spec)
    {
        var byId = concepts.ToDictionary(concept => concept.Id, StringComparer.Ordinal);
        var core = concepts.Where(concept => concept.Kind is "requirement" or "criterion").Select(concept => concept.Id).ToArray();
        var touching = core.SelectMany(id => model.Graph.Out(id).Concat(model.Graph.In(id))).Where(edge => Relations.Contains(edge.Relation));
        var ids = core.Concat(concepts.Where(concept => concept.Kind == "feature").Select(concept => concept.Id)).Concat(touching.SelectMany(edge => new[] { edge.From, edge.To }))
            .Where(byId.ContainsKey).ToHashSet(StringComparer.Ordinal);
        var objects = new List<RequirementObject>();
        foreach (var id in ids.Order(StringComparer.Ordinal))
        {
            var concept = byId[id];
            var role = concept.Kind switch { "requirement" => ObjectRole.Requirement, "criterion" => ObjectRole.Verification, _ => ObjectRole.Element };
            var fields = ReqifProfile.FieldsOf(role).Select(field => new KeyValuePair<string, string?>(field, concept.Fields.GetValueOrDefault(field)?.Value));
            var relations = model.Graph.Out(id).Where(edge => Relations.Contains(edge.Relation) && ids.Contains(edge.To)).Select(edge => (edge.Relation, edge.To));
            objects.Add(new(role, id, RequirementObject.FieldsOf(fields, relations)) { Chapter = spec, Location = concept.Location });
        }
        return new() { Title = spec, Origin = Origin, Objects = objects };
    }

    /// <summary>The record of what a file and the specification agree on: .rac-reqif.json beside the project that declares it, from the root.</summary>
    public static string RecordPath(ManifestWorkspace workspace, StaticModel model, string spec)
    {
        var root = Root(model, spec);
        var tree = root.Locations.First(location => location.IsInSource).SourceTree!;
        var project = workspace.Solution.GetDocument(tree)?.Project.Id;
        var folder = project != null && workspace.Manifests.GetValueOrDefault(project)?.ProjectFile is { } file ? Path.GetDirectoryName(Path.Combine(workspace.Root, file))!
            : Path.GetDirectoryName(tree.FilePath)!;
        return workspace.Relative(Path.Combine(folder, ReqifAgreement.FileName));
    }

    private static INamedTypeSymbol Root(StaticModel model, string spec) =>
        model.Graph.Nodes.Any(node => node.Id == spec && node.Kind == "spec") && model.Declarations.GetValueOrDefault(spec) is INamedTypeSymbol root ? root
            : throw new ArgumentException($"There is no specification {spec}. The specifications are {string.Join(", ", model.Graph.Nodes.Where(node => node.Kind == "spec").Select(node => node.Id).Order(StringComparer.Ordinal))}.");

    // ---- Export ----

    /// <summary>Writes the requirements of a specification to a ReqIF file, or a .reqifz archive by the extension, and records them as agreed.</summary>
    /// <param name="asOf">The time that the file gives, so that the same requirements give the same bytes.</param>
    public static async Task<ExchangeResult> ExportAsync(ManifestWorkspace workspace, StaticModel model, string spec, string path, DateTime asOf, CancellationToken cancel = default)
    {
        Root(model, spec);
        var (concepts, _) = await RequirementFields.ReadAsync(workspace, model, spec, cancel);
        var document = Document(model, concepts, spec);
        var archive = Path.GetExtension(path).Equals(".reqifz", StringComparison.OrdinalIgnoreCase);
        var record = RecordPath(workspace, model, spec);
        var written = new List<ExchangeFile> { Write(Path.GetFullPath(path), path, ReqifWriter.Write(document, asOf, archive)) };
        // The record last: until it is written, an inspection compares the file with what was agreed before.
        written.Add(Write(Path.Combine(workspace.Root, record), record, Encoding.UTF8.GetBytes(new ReqifAgreement(document, asOf).Write())));
        return new(ExchangeStatus.Clean, $"{document.Objects.Count(item => item.Role == ObjectRole.Requirement)} requirements of {spec} were written to {path}, with what verifies and what satisfies them.", written);
    }

    private static ExchangeFile Write(string file, string shown, byte[] bytes)
    {
        var action = !File.Exists(file) ? "create" : File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes) ? "unchanged" : "update";
        if (action != "unchanged")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
        return new(shown, action);
    }

    // ---- Inspect ----

    private sealed record Patch(ExchangeFinding Finding, string Id, string Field, string Expected, ValuePlace Place, string Text);

    private sealed record Relation(ExchangeFinding Finding, Edge Edge, bool Present);

    /// <summary>Tells what a ReqIF file asks of the sources of a specification, and what applying it would write. Nothing is written.</summary>
    public static async Task<SpecificationInspection> PreviewAsync(ManifestWorkspace workspace, StaticModel model, string spec, string path, CancellationToken cancel = default)
    {
        Root(model, spec);
        var diagnostics = new List<ExchangeDiagnostic>();
        if (!File.Exists(path))
            return new() { Status = ExchangeStatus.Invalid, Message = $"There is no ReqIF file at {path}. rac reqif export --spec {spec} --out {path} writes one.", Diagnostics = diagnostics };
        var bytes = File.ReadAllBytes(path);
        var content = ReqifReader.Read(bytes, Path.GetExtension(path).Equals(".reqifz", StringComparison.OrdinalIgnoreCase));
        diagnostics.AddRange(content.Diagnostics.Select(diagnostic => new ExchangeDiagnostic(diagnostic.Code, diagnostic.Severity.ToString().ToLowerInvariant(),
            diagnostic.Subject == null ? diagnostic.Message : $"{diagnostic.Subject}: {diagnostic.Message}", $"{path}(1,1)")));
        if (content.Document == null || content.HasErrors) return new() { Status = ExchangeStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is inspected: the file cannot be read." };

        var recordPath = RecordPath(workspace, model, spec);
        ReqifAgreement? record;
        try
        {
            var full = Path.Combine(workspace.Root, recordPath);
            record = File.Exists(full) ? ReqifAgreement.Read(recordPath, File.ReadAllText(full).Replace("\r\n", "\n", StringComparison.Ordinal)) : null;
        }
        catch (InvalidDataException error)
        {
            diagnostics.Add(new("record", "error", error.Message, $"{recordPath}(1,1)"));
            return new() { Status = ExchangeStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is inspected: the record of what was agreed cannot be read." };
        }

        var (concepts, notes) = await RequirementFields.ReadAsync(workspace, model, spec, cancel);
        diagnostics.AddRange(notes.Select(note => new ExchangeDiagnostic(note.Id, "information", note.Message, $"{note.File}({note.Line + 1},{note.Column + 1})")));
        var byId = concepts.ToDictionary(concept => concept.Id, StringComparer.Ordinal);
        var current = Document(model, concepts, spec);
        var agreed = record?.Document;
        var differences = ReqifComparison.Compare(agreed, current, content);
        var export = $"rac reqif export --spec {spec} --out {path}";

        var findings = new List<ExchangeFinding>();
        var patches = new List<Patch>();
        var relations = new List<Relation>();
        foreach (var difference in differences)
        {
            var concept = byId.GetValueOrDefault(difference.Id);
            var field = difference.Field;
            ExchangeFinding Found(ExchangeFindingKind kind, string message, string? rule = null, string? resolution = null) =>
                new(kind, field == null ? difference.Id : $"{difference.Id}.{field}", message) { Rule = rule, Resolution = resolution, Location = concept?.Location };
            var role = difference.Role switch { ObjectRole.Requirement => "requirement", ObjectRole.Verification => "criterion", _ => "concept" };

            if (field == null)
            {
                var unidentified = content.Unidentified.Contains(difference.Object);
                findings.Add(difference.Kind switch
                {
                    DifferenceKind.Removed => Found(ExchangeFindingKind.Unmapped, $"The file no longer holds this {role}. RaC never deletes what a requirements tool removed: the sources keep it.", null,
                        $"Delete it from the sources yourself, or export again to give it back to the tool: {export}."),
                    DifferenceKind.Added => Found(ExchangeFindingKind.Unmapped, $"The file holds a {role} that the specification does not have{(unidentified ? ", without a ForeignID" : "")}. " +
                        "RaC never adds one from a requirements tool: its class name gives its ID.", null,
                        Declaration(difference.Object!, spec, unidentified) is { } text ? $"Add it to the specification, for example: {text}" : "Add it to the specification yourself, or remove it from the tool."),
                    _ => current[difference.Id] != null
                        ? Found(ExchangeFindingKind.OutOfSync, $"The specification has this {role} since the file was exported, and the file does not.", null, $"Export again: {export}.")
                        : Found(ExchangeFindingKind.OutOfSync, $"The specification removed this {role} since the file was exported, and the file still has it.", null, $"Export again: {export}.")
                });
                continue;
            }

            var (was, now, there) = (Shown(difference.Agreed), Shown(difference.Current), Shown(difference.Observed));
            if (difference.Kind == DifferenceKind.OutOfSync)
            {
                findings.Add(Found(ExchangeFindingKind.OutOfSync, $"The sources changed it from {was} to {now} since the file was exported, and the file still has {was}.", null, $"Export again: {export}."));
                continue;
            }
            if (difference.Kind == DifferenceKind.Conflict)
            {
                findings.Add(Found(ExchangeFindingKind.Conflict, $"Both sides changed it: {was} was agreed, the sources now have {now}, and the file has {there}.", null,
                    "Decide which one holds, and undo the other, in the sources or in the tool. Nothing is written while both stand."));
                continue;
            }

            // ---- A proposal: what only the file changed ----

            if (RequirementField.RelationOf(field) is { } relation)
            {
                var (held, asked) = (Targets(difference.Current), Targets(difference.Observed));
                foreach (var (target, present) in asked.Except(held).Select(target => (target, true)).Concat(held.Except(asked).Select(target => (target, false))))
                {
                    var subject = Found(ExchangeFindingKind.Proposal, $"The file {(present ? "adds" : "removes")} {difference.Id} {relation} {target}.", Named(RelationRule));
                    if (!model.Graph.Nodes.Any(node => node.Id == target))
                        findings.Add(subject with { Kind = ExchangeFindingKind.Unmapped, Rule = null, Message = $"{subject.Message} The specification has no {target}.", Resolution = "Declare it in the sources first." });
                    else relations.Add(new(subject, new(difference.Id, relation, target), present));
                }
                continue;
            }
            var observed = difference.Observed ?? "";
            var value = concept?.Fields.GetValueOrDefault(field);
            if (concept == null || difference.Role == ObjectRole.Element || field is RequirementField.ShortName || difference.Role == ObjectRole.Verification && field != RequirementField.Text)
            {
                findings.Add(Found(ExchangeFindingKind.Unmapped, $"The file changes it from {now} to {there}. " + (field == RequirementField.ShortName ? "The ID of a concept is the start of its class name, which RaC never changes from a requirements tool."
                    : difference.Role == ObjectRole.Verification ? "The title of a criterion is its class name." : "No rule writes it back."), null, $"Change it in the sources yourself, or export again: {export}."));
                continue;
            }
            if (value?.Place is not { } place || observed.Length == 0)
            {
                findings.Add(Found(ExchangeFindingKind.Unmapped, $"The file changes it from {now} to {there}, and the sources do not write it as one value that RaC can replace{(value?.Note == null ? "" : $": {value.Note}")}", null,
                    Missing(concept, field, observed) ?? $"Change it in the sources yourself, or export again: {export}."));
                continue;
            }
            var rule = field switch { RequirementField.Name => NameRule, RequirementField.Text or RequirementField.Rationale => TextRule, _ => ClassificationRule };
            var proposal = Found(ExchangeFindingKind.Proposal, $"Its {field} was {now}, and the file has {there}. {Path.GetFileName(place.Path)}({place.Line + 1},{place.Column + 1}) holds it.", Named(rule));
            findings.Add(proposal);
            patches.Add(new(proposal, difference.Id, field, observed, place, place.IsString ? SymbolDisplay.FormatLiteral(observed, quote: true) : observed));
        }

        var conflict = findings.Any(finding => finding.Kind == ExchangeFindingKind.Conflict);
        if (conflict && (patches.Count > 0 || relations.Count > 0))
            return new() { Status = ExchangeStatus.Conflict, Diagnostics = diagnostics, Findings = [.. findings, .. relations.Select(item => item.Finding)],
                Message = "Nothing can be applied: a conflict blocks every write. Resolve it, then inspect again." };

        // ---- The sources that the proposals give, read again ----

        var original = workspace.Solution;
        var sources = new List<SourceChange>();
        (string Path, string Content)? next = null;
        if (patches.Count > 0 || relations.Count > 0)
        {
            try
            {
                var solution = original;
                foreach (var file in patches.GroupBy(patch => patch.Place.Path))
                {
                    var document = solution.GetDocumentIdsWithFilePath(file.Key).First();
                    var text = await solution.GetDocument(document)!.GetTextAsync(cancel);
                    solution = solution.WithDocumentText(document, text.WithChanges(file.Select(patch => new TextChange(new TextSpan(patch.Place.Start, patch.Place.Length), patch.Text))));
                }
                var read = model;
                foreach (var relation in relations)
                {
                    read = await ReadAgainAsync(workspace, solution, cancel);
                    var result = await ConceptEdits.ApplyAsync(workspace.Solution, read, relation.Present ? EditOperation.Add(relation.Edge) : EditOperation.Remove(relation.Edge), cancel);
                    if (result.Solution != null)
                    {
                        findings.Add(relation.Finding);
                        solution = result.Solution;
                    }
                    else findings.Add(relation.Finding with
                    {
                        Kind = ExchangeFindingKind.Unmapped, Rule = null, Message = $"{relation.Finding.Message} No rule writes it: {result.Refusal}", Resolution = "Change it in the sources yourself."
                    });
                }
                read = await ReadAgainAsync(workspace, solution, cancel);
                var (given, _) = await RequirementFields.ReadAsync(workspace, read, spec, cancel);
                var after = given.ToDictionary(concept => concept.Id, StringComparer.Ordinal);
                // A change that the sources do not show once they are read again was not taken back: it is not written.
                foreach (var lost in patches.Where(patch => !ReqifComparison.Same(after.GetValueOrDefault(patch.Id)?.Fields.GetValueOrDefault(patch.Field)?.Value, patch.Expected)))
                    diagnostics.Add(new("proposal-lost", "error", $"{lost.Finding.Subject}: the sources that the proposal gives do not read as '{lost.Expected}'. Nothing is proposed."));
                foreach (var lost in relations.Where(relation => findings.Contains(relation.Finding) && read.Graph.Out(relation.Edge.From).Contains(relation.Edge) != relation.Present))
                    diagnostics.Add(new("proposal-lost", "error", $"{lost.Finding.Subject}: the sources that the proposal gives do not read as {lost.Finding.Message} Nothing is proposed."));
                if (diagnostics.Any(diagnostic => diagnostic.Code == "proposal-lost"))
                    return new() { Status = ExchangeStatus.Invalid, Diagnostics = diagnostics, Findings = findings, Message = "Nothing is proposed." };

                foreach (var change in solution.GetChanges(original).GetProjectChanges().SelectMany(project => project.GetChangedDocuments()).OrderBy(id => original.GetDocument(id)!.FilePath, StringComparer.Ordinal))
                {
                    var (was, now) = (original.GetDocument(change)!, solution.GetDocument(change)!);
                    var (before, proposed) = ((await was.GetTextAsync(cancel)).ToString(), (await now.GetTextAsync(cancel)).ToString());
                    if (before != proposed) sources.Add(new(was.FilePath!, before, proposed, [.. (await now.GetTextChangesAsync(was, cancel)).OrderBy(edit => edit.Span.Start)]));
                }
                var agreedNext = new ReqifAgreement(ReqifComparison.Agree(agreed, Document(read, given, spec), content), content.CreationTime ?? record?.AsOf ?? DateTime.UnixEpoch).Write();
                if (agreedNext != record?.Write()) next = (recordPath, agreedNext);
            }
            finally
            {
                await RestoreAsync(workspace, original, cancel);
            }
        }

        var files = new List<ExchangeFile>();
        files.AddRange(sources.Select(source => new ExchangeFile(workspace.Relative(source.Path), "update")));
        if (next is { } written) files.Add(new(written.Path, record == null ? "create" : "update"));
        string? token = null;
        if (sources.Count > 0)
        {
            var digest = new StringBuilder($"{Operation}\n{spec}\n{ReqifProfile.Version}\nobserved {Convert.ToHexStringLower(SHA256.HashData(bytes))}\n");
            if (record != null) digest.Append($"record {Digest(record.Write())}\n");
            foreach (var finding in findings) digest.Append($"finding {finding}\n");
            foreach (var source in sources) digest.Append($"source {workspace.Relative(source.Path)}={Digest(source.Before)}>{Digest(source.After)}\n");
            if (next is { } agreement) digest.Append($"agreed {Digest(agreement.Content)}\n");
            token = $"{Operation}:{spec}:{Digest(digest.ToString())[..32]}";
        }
        return new()
        {
            Status = conflict ? ExchangeStatus.Conflict : findings.Count > 0 || token != null ? ExchangeStatus.Pending : ExchangeStatus.Clean,
            Diagnostics = diagnostics,
            Findings = findings,
            Edits = [.. sources.SelectMany(source => Edits(workspace.Relative(source.Path), source))],
            Files = token == null ? [] : files,
            Token = token,
            Sources = token == null ? [] : sources,
            Record = token == null ? null : next
        };
    }

    // The sources as a solution gives them, read again. The workspace holds that solution until it is restored.
    private static async Task<StaticModel> ReadAgainAsync(ManifestWorkspace workspace, Solution solution, CancellationToken cancel)
    {
        if (!ReferenceEquals(solution, workspace.Solution) && !workspace.Workspace.TryApplyChanges(solution))
            throw new InvalidOperationException("The workspace refused the proposed sources.");
        return await StaticReader.ReadAsync(workspace, requireNoErrors: false, cancel: cancel);
    }

    private static async Task RestoreAsync(ManifestWorkspace workspace, Solution original, CancellationToken cancel)
    {
        var solution = workspace.Solution;
        foreach (var change in solution.GetChanges(original).GetProjectChanges().SelectMany(project => project.GetChangedDocuments()))
            solution = solution.WithDocumentText(change, await original.GetDocument(change)!.GetTextAsync(cancel));
        if (!ReferenceEquals(solution, workspace.Solution)) workspace.Workspace.TryApplyChanges(solution);
    }

    private static IEnumerable<SourceEdit> Edits(string path, SourceChange source)
    {
        var text = SourceText.From(source.Before);
        foreach (var change in source.Changes)
        {
            var line = text.Lines.GetLinePosition(change.Span.Start);
            yield return new(path, line.Line + 1, line.Character + 1, text.ToString(change.Span), change.NewText ?? "");
        }
    }

    private static string Digest(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string Shown(string? value) => value == null ? "nothing" : value.Length > 160 ? $"'{value[..157]}...'" : $"'{value}'";

    private static string[] Targets(string? value) => (value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // What a class must declare so that a field that it does not write can take the value that the file gives.
    private static string? Missing(ConceptFields concept, string field, string observed)
    {
        var name = concept.Type?.Name ?? concept.Id;
        var declared = concept.Fields.GetValueOrDefault(field)?.Declared == true;
        string Value(string other) => other == field ? observed : concept.Fields.GetValueOrDefault(other)?.Value ?? "";
        var parameter = field == RequirementField.Level ? "Level" : "Priority";
        return field switch
        {
            RequirementField.Name => $"Override Title in {name}: public override string Title => {SymbolDisplay.FormatLiteral(observed, quote: true)}; or rename the class after its ID: the start of its name keeps the ID.",
            RequirementField.Level or RequirementField.Priority when Declares(concept, "Classification") && !declared =>
                $"Give {parameter}: {parameter}.{observed} to the Classification of {name}.",
            RequirementField.Level or RequirementField.Priority when !declared =>
                $"Add to {name}: public override Classification Classification => new(Level.{Value(RequirementField.Level)}, Priority.{Value(RequirementField.Priority)});",
            RequirementField.Status when !declared => $"Add to {name}: public override Lifecycle Lifecycle => Lifecycle.{observed};",
            RequirementField.Version => $"Write in {name}: public override Version? Version => new({observed.Replace(".", ", ", StringComparison.Ordinal)});",
            RequirementField.Kind or RequirementField.Quality when !declared => $"Derive {name} from the requirement class of RaC.Sdk that gives {field} {observed}, such as {observed}Requirement.",
            RequirementField.Rationale => $"Give the Intent of {name} its reason: new(Why: {SymbolDisplay.FormatLiteral(observed, quote: true)}, ...).",
            _ => null
        };
    }

    private static bool Declares(ConceptFields concept, string property) =>
        concept.Type?.GetMembers(property).OfType<IPropertySymbol>().Any(member => member.Locations.Any(location => location.IsInSource)) == true;

    // The class of a requirement that a tool created, on one line, for the author to place in the specification.
    private static string? Declaration(RequirementObject item, string spec, bool unidentified)
    {
        if (item.Role != ObjectRole.Requirement) return null;
        var local = !unidentified && item.Id.StartsWith(spec + ":", StringComparison.Ordinal) ? item.Id[(spec.Length + 1)..] : "REQ-NNN";
        var words = string.Join('_', (item[RequirementField.Name] ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => new string([.. word.Where(char.IsLetterOrDigit)])).Where(word => word.Length > 0).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        var name = local.Replace('-', '_') + (words.Length > 0 ? "_" + words : "");
        var kind = item[RequirementField.Quality] is { } quality ? $"{quality}Requirement" : $"{item[RequirementField.Kind] ?? "Functional"}Requirement";
        var text = new StringBuilder($"public sealed class {name} : {kind} {{ public override string Statement => {SymbolDisplay.FormatLiteral(item[RequirementField.Text] ?? "", quote: true)}; ");
        text.Append($"public override Intent Intent => new(Why: {SymbolDisplay.FormatLiteral(item[RequirementField.Rationale] ?? "State why this requirement exists.", quote: true)}); ");
        if (item[RequirementField.Level] != null || item[RequirementField.Priority] != null)
            text.Append($"public override Classification Classification => new(Level.{item[RequirementField.Level] ?? "Component"}, Priority.{item[RequirementField.Priority] ?? "Must"}); ");
        if (item[RequirementField.Status] is { } status && status != RequirementFields.DefaultLifecycle) text.Append($"public override Lifecycle Lifecycle => Lifecycle.{status}; ");
        return text.Append('}').ToString();
    }

    // ---- Apply ----

    /// <summary>
    /// Writes what a reviewed inspection proposed: the characters of the sources, then the record. The inspection is
    /// computed again from the files as they are: when it is not the one that the token names, or when a conflict
    /// stands, nothing is written. A failure while writing gives every file its bytes back. Call <see cref="Recover"/>
    /// before the sources are read.
    /// </summary>
    public static async Task<ExchangeResult> ApplyAsync(ManifestWorkspace workspace, StaticModel model, string spec, string path, string proposal, Action<string>? beforeWrite = null,
        CancellationToken cancel = default)
    {
        if (SpecOf(proposal) != spec) throw new ArgumentException($"'{proposal}' is not a token of rac reqif inspect --spec {spec}.");
        var inspection = await PreviewAsync(workspace, model, spec, path, cancel);
        if (inspection.Status == ExchangeStatus.Invalid) return new(ExchangeStatus.Invalid, inspection.Message ?? "Nothing was written: the inputs have errors.", []);
        if (inspection.Status == ExchangeStatus.Conflict) return new(ExchangeStatus.Conflict, "Nothing was written: a conflict blocks every write. Resolve it, then inspect again.", []);
        if (inspection.Token != proposal)
            return new(ExchangeStatus.Conflict, $"Nothing was written: the proposal {proposal} is not what the files give now{(inspection.Token == null ? ", which is nothing to apply" : $", which is {inspection.Token}")}. " +
                "Review rac reqif inspect --diff again.", []);

        // The bytes of each source, right before the first write: an editor may have saved one since it was read.
        var patched = new List<(string Path, byte[] Bytes)>();
        foreach (var source in inspection.Sources)
        {
            var bytes = File.ReadAllBytes(source.Path);
            var edits = source.Changes.Select(change => new TextEdit(change.Span.Start, change.Span.Length, change.NewText ?? ""));
            // The patch writes a line end as the file writes its own, where Roslyn may have written another one.
            if (Decoded(bytes) != source.Before || TextPatch.Apply(bytes, edits, normalized: false) is not (var written, var text) || Lf(text) != Lf(source.After))
                return new(ExchangeStatus.Conflict, $"Nothing was written: {workspace.Relative(source.Path)} changed since it was read, or is not UTF-8 text.", []);
            patched.Add((workspace.Relative(source.Path), written));
        }
        var files = new List<ExchangeFile>();
        var transaction = new FileTransaction(workspace.Root, JournalFolder) { BeforeWrite = beforeWrite };
        try
        {
            foreach (var (source, bytes) in patched)
                if (transaction.Write(source, bytes)) files.Add(new(source, "update"));
            // The record last: until it is written, the next inspection still sees the proposals.
            if (inspection.Record is { } record)
            {
                var exists = File.Exists(Path.Combine(workspace.Root, record.Path));
                if (transaction.Write(record.Path, record.Content)) files.Add(new(record.Path, exists ? "update" : "create"));
            }
            transaction.Commit();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            var back = transaction.Rollback();
            return new(ExchangeStatus.Conflict, $"Nothing was kept: {error.Message} {back.Count} files have their bytes back.", []);
        }
        return new(ExchangeStatus.Clean, $"{files.Count} files were written. Build the specification again before the next trace.", files);
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string? Decoded(byte[] bytes)
    {
        var mark = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, mark, bytes.Length - mark);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}
