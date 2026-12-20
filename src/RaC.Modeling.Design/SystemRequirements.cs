using System.Text;
using RaC.Interchange.ReqIF;
using RaC.Modeling.Transformations;

namespace RaC.Modeling.Design;

/// <summary>
/// The requirements of a system as a requirement document: the requirements with their classification, the
/// verification cases that verify them, and what satisfies them. It is what rac design export writes as ReqIF, and what
/// a ReqIF file is compared with.
/// </summary>
public static class SystemRequirements
{
    /// <summary>The origin that the document gives, written in the header of a ReqIF file.</summary>
    public const string Origin = "sysml";

    /// <summary>What the designs hold now.</summary>
    /// <param name="title">The title of the document, such as the name of the system.</param>
    public static RequirementDocument Of(DesignSet designs, string title)
    {
        var objects = new List<RequirementObject>();
        foreach (var requirement in designs.Requirements)
        {
            var fields = new List<KeyValuePair<string, string?>>
            {
                new(RequirementField.Name, requirement.Name), new(RequirementField.ShortName, requirement.ShortName), new(RequirementField.Text, requirement.Text)
            };
            fields.AddRange(requirement.Classification.Where(pair => RequirementField.All.Contains(pair.Key)).Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));
            objects.Add(new(ObjectRole.Requirement, requirement.Id, RequirementObject.FieldsOf(fields, [])) { Chapter = requirement.Package ?? "", Location = requirement.Location });
        }
        foreach (var verification in designs.Requirements.SelectMany(requirement => requirement.Verifications.Select(verification => (Requirement: requirement.Id, Verification: verification)))
                     .GroupBy(pair => pair.Verification.Id, StringComparer.Ordinal))
        {
            var first = verification.First().Verification;
            var fields = new KeyValuePair<string, string?>[] { new(RequirementField.Name, first.Name), new(RequirementField.ShortName, first.ShortName), new(RequirementField.Text, first.Text) };
            objects.Add(new(ObjectRole.Verification, verification.Key, RequirementObject.FieldsOf(fields, verification.Select(pair => ("verifies", pair.Requirement))))
                { Chapter = first.Package ?? "", Location = first.Location });
        }
        foreach (var satisfier in designs.Requirements.SelectMany(requirement => requirement.SatisfiedBy.Select(satisfier => (Requirement: requirement.Id, Satisfier: satisfier)))
                     .GroupBy(pair => pair.Satisfier.Id, StringComparer.Ordinal))
        {
            var first = satisfier.First().Satisfier;
            Satisfies(objects, new(ObjectRole.Element, satisfier.Key, RequirementObject.FieldsOf([new(RequirementField.Name, first.Name)], satisfier.Select(pair => ("satisfies", pair.Requirement))))
                { Chapter = first.Package ?? "", Location = first.Location });
        }
        return new() { Title = title, Origin = Origin, Objects = [.. objects.OrderBy(item => item.Role).ThenBy(item => item.Id, StringComparer.Ordinal)] };
    }

    // What satisfies a requirement is an object of its own, unless it is a requirement or a verification case already:
    // the relation is then a field of that one, since an ID names one object.
    private static void Satisfies(List<RequirementObject> objects, RequirementObject element)
    {
        var index = objects.FindIndex(item => item.Id == element.Id);
        if (index < 0)
        {
            objects.Add(element);
            return;
        }
        var fields = new SortedDictionary<string, string>(objects[index].Fields.ToDictionary(), StringComparer.Ordinal);
        foreach (var (field, value) in element.Fields.Where(pair => RequirementField.IsRelation(pair.Key))) fields[field] = value;
        objects[index] = objects[index] with { Fields = fields };
    }

    /// <summary>The title of the document of a workspace: the name of the file of its system, such as Saga.</summary>
    public static string TitleOf(DesignWorkspace workspace) => Path.GetFileNameWithoutExtension(workspace.Manifest?.System ?? workspace.ManifestPath);

    /// <summary>The record of what a ReqIF file and the system last agreed on, from the root, such as models/.rac-reqif.json. It is committed.</summary>
    public static string RecordPath(DesignWorkspace workspace) => workspace.Models.Length == 0 ? ReqifAgreement.FileName : $"{workspace.Models}/{ReqifAgreement.FileName}";

    /// <summary>The record of the workspace, or null when there is none.</summary>
    /// <exception cref="InvalidDataException">The record cannot be read.</exception>
    public static ReqifAgreement? Record(DesignWorkspace workspace)
    {
        var file = Path.Combine(workspace.Root, RecordPath(workspace));
        return File.Exists(file) ? ReqifAgreement.Read(RecordPath(workspace), File.ReadAllText(file).Replace("\r\n", "\n", StringComparison.Ordinal)) : null;
    }

    /// <summary>
    /// Writes the requirements of the system to a ReqIF file, or to a .reqifz archive by the extension of the path, and
    /// records them as what the file and the system agree on (see <see cref="RecordPath"/>). Only what the baseline
    /// accepted is written: while the derivation has changes that nobody accepted, nothing is.
    /// </summary>
    /// <param name="asOf">The time that the file gives for its creation and for each object, so that the same requirements give the same bytes.</param>
    public static ApplyResult Export(DesignWorkspace workspace, string path, DateTime asOf)
    {
        var derivation = workspace.Derive();
        if (derivation.Status == DesignStatus.Invalid) return new(DesignStatus.Invalid, "Nothing was written: the inputs have errors.", []);
        if (derivation.Status == DesignStatus.Pending)
            return new(DesignStatus.Pending, derivation.IsInitial ? "Nothing was written: the designs have no accepted baseline yet. Review rac design derive --diff and apply it, then export."
                : $"Nothing was written: the designs have {derivation.Changes.Count} changes that nobody accepted. Review rac design derive --diff and apply it, then export.", []);
        var document = Of(workspace.Designs!, TitleOf(workspace));
        var archive = Path.GetExtension(path).Equals(".reqifz", StringComparison.OrdinalIgnoreCase);
        var written = new List<FilePreview> { Write(Path.GetFullPath(path), path, ReqifWriter.Write(document, asOf, archive)) };
        // The record last: until it is written, an inspection compares the file with what was agreed before.
        written.Add(Write(Path.Combine(workspace.Root, RecordPath(workspace)), RecordPath(workspace), Encoding.UTF8.GetBytes(new ReqifAgreement(document, asOf).Write())));
        return new(DesignStatus.Clean, $"{workspace.Designs!.Requirements.Count} requirements were written to {path}, with what verifies and what satisfies them.", written);
    }

    private static FilePreview Write(string file, string shown, byte[] bytes)
    {
        var action = !File.Exists(file) ? "create" : File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes) ? "unchanged" : "update";
        if (action != "unchanged")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
        }
        return new(shown, action);
    }
}
