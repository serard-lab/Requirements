using System.Security.Cryptography;
using System.Text;
using RaC.Interchange.ReqIF;
using RaC.Interchange.Sysml;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Design;

/// <summary>A ReqIF file that a requirements tool may have changed, such as one that rac design export --reqif wrote.</summary>
/// <param name="Path">A .reqif file, or a .reqifz archive.</param>
public sealed record ReqifFile(string Path) : InspectionSource(DesignInspector.Reqif);

public static partial class DesignInspector
{
    /// <summary>The side that --from reqif names.</summary>
    public const string Reqif = "reqif";

    /// <summary>What a token of an inspection of requirements names instead of a plan: the whole system, which no plan owns.</summary>
    public const string System = "system";

    /// <summary>The rules that take a change of a requirements tool back to the system, each a proposal that a review accepts.</summary>
    public const string NameRule = "reqif-name", TextRule = "reqif-text", ClassificationRule = "reqif-classification";

    private sealed record RequirementEdit(InspectionFinding Finding, string Field, string Observed, string Short, string Qualified);

    // The requirements of the system, compared with a ReqIF file three ways: what the baseline accepted, what the system
    // holds now, and what the file holds. A change of a name, a text or a classification that only the file made goes
    // back to the text of the system. Everything else is a finding that names the decision.
    private static Inspection Requirements(DesignWorkspace workspace, Derivation derivation, ReqifFile file)
    {
        var designs = workspace.Designs!;
        var model = workspace.Model!;
        var manifest = Path.Combine(workspace.Root, workspace.ManifestPath);
        var diagnostics = new List<ModelDiagnostic>(derivation.Diagnostics);
        var path = Path.GetFullPath(file.Path);
        if (!File.Exists(path))
        {
            diagnostics.Add(new("no-file", DiagnosticSeverity.Error, $"There is no ReqIF file at {file.Path}.") { Resolution = $"rac design export {workspace.ManifestPath} --reqif {file.Path} writes one." });
            return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is inspected: there is no file." };
        }
        var bytes = File.ReadAllBytes(path);
        var content = ReqifReader.Read(bytes, Path.GetExtension(path).Equals(".reqifz", StringComparison.OrdinalIgnoreCase));
        diagnostics.AddRange(content.Diagnostics.Select(diagnostic => new ModelDiagnostic(diagnostic.Code, diagnostic.Severity switch
        {
            ReqifSeverity.Error => DiagnosticSeverity.Error, ReqifSeverity.Warning => DiagnosticSeverity.Warning, _ => DiagnosticSeverity.Information
        }, diagnostic.Subject == null ? diagnostic.Message : $"{diagnostic.Subject}: {diagnostic.Message}") { Location = $"{file.Path}(1,1)" }));
        if (content.Document == null || content.HasErrors) return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is inspected: the file cannot be read." };

        ReqifAgreement? record;
        try
        {
            record = SystemRequirements.Record(workspace);
        }
        catch (InvalidDataException error)
        {
            diagnostics.Add(new("record", DiagnosticSeverity.Error, error.Message) { Location = $"{SystemRequirements.RecordPath(workspace)}(1,1)",
                Resolution = "Restore the file from the repository, or export again, which writes it." });
            return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Message = "Nothing is inspected: the record of what was agreed cannot be read." };
        }

        var digest = new StringBuilder($"{Operation}\n{System}@{Reqif}\n{Rules.Version} {SysmlReader.Version} {ReqifProfile.Version}\n{derivation.Token}\n");
        digest.Append($"observed {Convert.ToHexStringLower(SHA256.HashData(bytes))}\n");
        if (record != null) digest.Append($"record {DesignWorkspace.Digest(record.Write())}\n");

        // ---- Three sides: what was agreed, what the system holds now, what the file holds ----

        // What was agreed is what the file was exported with, or what an apply accepted: the baseline moves when the
        // system changes, and the file does not. Without a record, the system is taken as agreed.
        var title = SystemRequirements.TitleOf(workspace);
        var current = SystemRequirements.Of(designs, title);
        var agreed = record?.Document;
        var differences = ReqifComparison.Compare(agreed, current, content);
        var export = $"rac design export {workspace.ManifestPath} --reqif {file.Path}";

        var findings = new List<InspectionFinding>();
        var edits = new List<RoutedEdit>();
        var expectations = new List<Expectation>();
        var classifications = new Dictionary<SysmlElement, List<RequirementEdit>>();
        SysmlElement? ElementOf(string id) => model.Ids.GetValueOrDefault(id) ?? model.Find(id);

        foreach (var difference in differences)
        {
            var element = ElementOf(difference.Id);
            var field = difference.Field;
            InspectionFinding Found(FindingKind kind, string message, string? rule = null, string? resolution = null) =>
                new(kind, System, field == null ? difference.Id : $"{difference.Id}.{field}", message)
                    { Owner = element?.File, Rule = rule, Resolution = resolution, Location = element?.NameSpan.ToString() };

            if (field == null)
            {
                var role = Role(difference.Role);
                findings.Add(difference.Kind switch
                {
                    DifferenceKind.Removed => Found(FindingKind.Unmapped, $"The file no longer holds this {role}. RaC never deletes what a requirements tool removed: the system keeps it.", null,
                        $"Remove it from the system yourself, or export again to give it back to the tool: {export}."),
                    DifferenceKind.Added => Found(FindingKind.Unmapped, $"The file holds a {role} that the system does not have{(content.Unidentified.Contains(difference.Object) ? ", without a ForeignID" : "")}. " +
                        "RaC never adds one from a requirements tool: the system chooses its place and its persistent ID.", null,
                        Declaration(difference.Object!, !content.Unidentified.Contains(difference.Object)) is { } text ? $"Add it to the system, for example: {text}" : "Add it to the system yourself, or remove it from the tool."),
                    _ => current[difference.Id] != null
                        ? Found(FindingKind.OutOfSync, $"The system has this {role} since the file was exported, and the file does not.", null, $"Export again: {export}.")
                        : Found(FindingKind.OutOfSync, $"The system removed this {role} since the file was exported, and the file still has it.", null, $"Export again: {export}.")
                });
                continue;
            }

            var (was, now, there) = (Shown(difference.Agreed), Shown(difference.Current), Shown(difference.Observed));
            if (difference.Kind == DifferenceKind.OutOfSync)
            {
                findings.Add(Found(FindingKind.OutOfSync, $"The system changed it from {was} to {now} since the file was exported, and the file still has {was}.", null, $"Export again: {export}."));
                continue;
            }
            if (difference.Kind == DifferenceKind.Conflict)
            {
                findings.Add(Found(FindingKind.Conflict, $"Both sides changed it: {was} was agreed, the system now has {now}, and the file has {there}.", null,
                    "Decide which one holds, and undo the other, in the system or in the tool. Nothing is written while both stand."));
                continue;
            }

            // ---- A proposal: what only the file changed ----

            if (RequirementField.RelationOf(field) is { } relation)
            {
                var (held, asked) = (Targets(difference.Current), Targets(difference.Observed));
                var change = string.Join("; ", new[]
                {
                    asked.Except(held).ToArray() is { Length: > 0 } added ? $"it adds {string.Join(", ", added)}" : null,
                    held.Except(asked).ToArray() is { Length: > 0 } removed ? $"it removes {string.Join(", ", removed)}" : null
                }.OfType<string>());
                findings.Add(Found(FindingKind.Unmapped, $"The file changes what {difference.Id} {relation}: {change}. What satisfies and what verifies a requirement is a decision of the system, which RaC does not take from a requirements tool.", null,
                    relation == "satisfies" ? $"Write satisfy <requirement> by {element?.Name ?? difference.Id}; in the system, or export again: {export}."
                        : $"Write verify <requirement>; in the objective of {element?.Name ?? difference.Id}, or export again: {export}."));
                continue;
            }
            if (element == null || difference.Role == ObjectRole.Element)
            {
                findings.Add(Found(FindingKind.Unmapped, element == null ? "The system no longer has it." : $"The file changes it from {now} to {there}. What satisfies a requirement belongs to the design of the system, which RaC does not change from a requirements tool.", null,
                    $"Change it in the system yourself, or export again: {export}."));
                continue;
            }
            var observed = difference.Observed ?? "";
            switch (field)
            {
                case RequirementField.Name when element.Id == null:
                    findings.Add(Found(FindingKind.Unmapped, $"The file renames it from {now} to {there}, and it has no persistent ID: its identity is its name, which a rename would change.", null,
                        "Give it a persistent ID with @Id, then inspect again."));
                    break;
                case RequirementField.Name:
                case RequirementField.Text:
                    try
                    {
                        var changed = field == RequirementField.Name ? SysmlEdits.Rename(model, element, observed, unrestricted: true) : SysmlEdits.Redoc(model, element, observed);
                        var finding = Found(FindingKind.Proposal, $"Its {field} was {now}, and the file has {there}. The system owns it: {element} at {element.NameSpan}.",
                            Rules.Named(field == RequirementField.Name ? NameRule : TextRule));
                        findings.Add(finding);
                        edits.Add(new(changed, changed));
                        var key = $"{DesignFacts.System}#{difference.Id}";
                        expectations.Add(new(finding, $"{difference.Id} has the {field} {there}", facts => facts.TryGetValue(key, out var fields) && ReqifComparison.Same(fields.GetValueOrDefault(field), observed)));
                    }
                    catch (ArgumentException error)
                    {
                        findings.Add(Found(FindingKind.Unmapped, $"The file changes it from {now} to {there}, which RaC cannot write: {error.Message}", null, "Make the change in the system yourself."));
                    }
                    break;
                case RequirementField.ShortName:
                    findings.Add(Found(FindingKind.Unmapped, $"The file changes it from {now} to {there}. RaC does not change a short name from a requirements tool: the text of the system may name the element by it.", null,
                        $"Change <{SysmlEdits.Name(observed)}> in the system yourself, or export again: {export}."));
                    break;
                default:
                    if (observed.Length == 0)
                    {
                        findings.Add(Found(FindingKind.Unmapped, $"The file leaves it empty, and the system has {now}. RaC does not remove a value of the system from a requirements tool.", null,
                            $"Remove {field} from the @Requirement of {element.Name} yourself, or export again: {export}."));
                        break;
                    }
                    var classified = Found(FindingKind.Proposal, $"Its {field} was {now}, and the file has {there}. The system owns it: the @Requirement of {element} at {element.NameSpan}.", Rules.Named(ClassificationRule));
                    var (written, qualified) = RequirementField.Enumerations.TryGetValue(field, out var enumeration)
                        ? ($"{enumeration.Name}::{observed}", $"Rac::{enumeration.Name}::{observed}") : (SysmlEdits.String(observed), SysmlEdits.String(observed));
                    if (!classifications.TryGetValue(element, out var changes)) classifications[element] = changes = [];
                    changes.Add(new(classified, field, observed, written, qualified));
                    break;
            }
        }

        // The classification of a requirement is one metadata usage: its changes are written together.
        foreach (var (element, changes) in classifications)
        {
            try
            {
                var written = SysmlEdits.Annotate(model, element, SysmlReader.RequirementMetadata, "Requirement", [.. changes.Select(change => (change.Field, change.Short))]);
                var qualified = SysmlEdits.Annotate(model, element, SysmlReader.RequirementMetadata, "Rac::Requirement", [.. changes.Select(change => (change.Field, change.Qualified))]);
                edits.Add(new(written, qualified));
                var key = $"{DesignFacts.System}#{element.Identity}";
                foreach (var change in changes)
                {
                    findings.Add(change.Finding);
                    expectations.Add(new(change.Finding, $"{element.Identity} has the {change.Field} {change.Observed}",
                        facts => facts.TryGetValue(key, out var fields) && fields.GetValueOrDefault(change.Field) == change.Observed));
                }
            }
            catch (ArgumentException error)
            {
                findings.AddRange(changes.Select(change => change.Finding with
                {
                    Kind = FindingKind.Unmapped, Rule = null, Message = $"{change.Finding.Message} RaC cannot write it: {error.Message}", Resolution = "Make the change in the system yourself."
                }));
            }
        }

        var conflict = findings.Any(finding => finding.Kind == FindingKind.Conflict);
        var unaccepted = derivation.Status == DesignStatus.Pending;
        string? message = null;

        // ---- The inputs that the proposals give ----

        DesignWorkspace? proposed = null;
        var sysml = new List<(string Path, IReadOnlyList<SysmlEdit> Edits, string Text)>();
        if (edits.Count > 0 && conflict) message = "Nothing can be applied: a conflict blocks every write. Resolve it, then inspect again.";
        else if (edits.Count > 0 && unaccepted)
            message = derivation.IsInitial ? "Nothing can be applied: the designs have no accepted baseline yet. Review rac design derive --diff and apply it, then inspect again."
                : $"Nothing can be applied: the designs have {derivation.Changes.Count} changes that nobody accepted. Review rac design derive --diff and apply it, then inspect again.";
        else if (edits.Count > 0)
        {
            IReadOnlyDictionary<string, string> Inputs(bool qualified)
            {
                sysml = [];
                foreach (var group in edits.SelectMany(edit => qualified ? edit.Qualified : edit.Short).Distinct().GroupBy(edit => edit.Span.File))
                    sysml.Add((group.Key, [.. group], SysmlEdits.Apply(model.Files.First(candidate => candidate.Path == group.Key), group)));
                return sysml.ToDictionary(input => input.Path, input => input.Text, StringComparer.Ordinal);
            }
            try
            {
                proposed = DesignWorkspace.Load(manifest, Inputs(qualified: false));
                // The short name of an enumeration is not always in scope where the requirement is written.
                if (proposed.IsInvalid && edits.Any(edit => !edit.Short.SequenceEqual(edit.Qualified))) proposed = DesignWorkspace.Load(manifest, Inputs(qualified: true));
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
            // A change that the system does not show once it is read again was not taken back: it is not written.
            var given = DesignFacts.Of(proposed.Designs!);
            foreach (var lost in expectations.Where(expectation => !expectation.Holds(given)))
                diagnostics.Add(new("proposal-lost", DiagnosticSeverity.Error, $"{lost.Finding.Subject}: the system that the proposed text gives does not show the change ({lost.Description}). Nothing is proposed.")
                    { Rule = lost.Finding.Rule, Resolution = "Make the change in the system yourself, where the rule cannot." });
            if (diagnostics.Any(diagnostic => diagnostic.Code == "proposal-lost")) return new() { Status = DesignStatus.Invalid, Diagnostics = diagnostics, Findings = findings, Message = "Nothing is proposed." };
        }

        var after = proposed?.Derive();
        // What the file and the system agree on once the proposals hold. A difference that stays is told the same way next time.
        var records = new List<(string File, string Shown, string Content)>();
        if (proposed != null)
        {
            var next = new ReqifAgreement(ReqifComparison.Agree(agreed, SystemRequirements.Of(proposed.Designs!, title), content), content.CreationTime ?? record?.AsOf ?? DateTime.UnixEpoch).Write();
            if (next != record?.Write()) records.Add((Path.Combine(workspace.Root, SystemRequirements.RecordPath(workspace)), SystemRequirements.RecordPath(workspace), next));
        }
        var files = new List<FilePreview>();
        files.AddRange(sysml.Select(input => new FilePreview(input.Path, "update")));
        files.AddRange((after?.FileChanges ?? []).Where(change => change.Action != "unchanged"));
        files.AddRange(records.Select(written => new FilePreview(written.Shown, record == null ? "create" : "update")));
        if (after?.Status == DesignStatus.Pending) files.Add(new(workspace.BaselinePath, "update"));

        string? token = null;
        if (files.Count > 0)
        {
            foreach (var finding in findings) digest.Append($"finding {finding}\n");
            foreach (var input in sysml) digest.Append($"input {input.Path}={DesignWorkspace.Digest(input.Text)}\n");
            digest.Append($"derive {after?.Token}\n");
            foreach (var written in records) digest.Append($"record {written.Shown}={DesignWorkspace.Digest(written.Content)}\n");
            token = $"{Operation}:{System}@{Reqif}:{DesignWorkspace.Digest(digest.ToString())[..32]}";
        }

        return new()
        {
            Status = conflict ? DesignStatus.Conflict : findings.Count > 0 || token != null ? DesignStatus.Pending : DesignStatus.Clean,
            Diagnostics = diagnostics,
            Message = message,
            Findings = findings,
            Edits = [.. sysml.SelectMany(input => input.Edits.OrderBy(edit => edit.Span.Start).Select(edit => new InputEdit(input.Path, edit.Span.Line, edit.Span.Column,
                model.Files.First(candidate => candidate.Path == input.Path).Text.Substring(edit.Span.Start, edit.Span.Length), edit.Text)))],
            Changes = after?.Changes ?? [],
            Files = files,
            Token = token,
            Writes = token == null ? null : new(sysml, [], after, records)
        };
    }

    private static string Role(ObjectRole role) => role switch
    {
        ObjectRole.Requirement => "requirement", ObjectRole.Verification => "verification case", _ => "element that satisfies a requirement"
    };

    private static string Shown(string? value) => value == null ? "nothing" : value.Length > 160 ? $"'{value[..157]}...'" : $"'{value}'";

    private static string[] Targets(string? value) => (value ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // The SysML of an object that a tool created, on one line, for the author to place in the system.
    private static string? Declaration(RequirementObject item, bool identified)
    {
        var keyword = item.Role switch { ObjectRole.Requirement => "requirement", ObjectRole.Verification => "verification", _ => null };
        if (keyword == null) return null;
        var text = new StringBuilder(keyword);
        if (item[RequirementField.ShortName] is { Length: > 0 } shortName) text.Append($" <{SysmlEdits.Name(shortName)}>");
        text.Append(' ').Append(SysmlEdits.Name(item[RequirementField.Name] is { Length: > 0 } name ? name : "unnamed")).Append(" {");
        if (item[RequirementField.Text] is { Length: > 0 } doc && !doc.Contains("*/", StringComparison.Ordinal)) text.Append($" doc /* {RequirementField.Normalize(doc)} */");
        text.Append(identified ? $" @Id {{ id = {SysmlEdits.String(item.Id)}; }}" : " @Id { id = \"<a persistent ID>\"; }");
        var values = RequirementField.All.Where(field => field is not (RequirementField.Name or RequirementField.ShortName or RequirementField.Text) && item[field] is { Length: > 0 })
            .Select(field => $"{field} = {(RequirementField.Enumerations.TryGetValue(field, out var enumeration) ? $"{enumeration.Name}::{item[field]}" : SysmlEdits.String(item[field]!))};").ToArray();
        if (values.Length > 0) text.Append($" @Requirement {{ {string.Join(' ', values)} }}");
        return text.Append(" }").ToString();
    }
}
