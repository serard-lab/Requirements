using System.Text.Json;
using RaC.Modeling.Transformations;
using Facts = System.Collections.Generic.SortedDictionary<string, System.Collections.Generic.SortedDictionary<string, string>>;

namespace RaC.Modeling.Design;

/// <summary>
/// What the code of one workspace last agreed with: for each declaration that a design gives, the name and the type
/// that its UML element had then. It is the third side of a comparison. Without it, code that did not follow a change
/// of the system would read as code that changed. The file is committed with the workspace. A folder of UML files that
/// rac design derive --out wrote has one too, <see cref="UmlFileName"/>, with what the files held when they were written.
/// </summary>
/// <param name="Unit">The ID of the plan or of the shared package, or system for the UML files of the whole system.</param>
/// <param name="From">The language of the workspace, such as csharp, or uml.</param>
/// <param name="Agreed">By UML element, as resource#id: the fields that are compared.</param>
internal sealed record DesignAgreement(string Unit, string From, Facts Agreed)
{
    /// <summary>The file of the record, in the folder of the workspace.</summary>
    public const string FileName = ".rac-design.json";

    /// <summary>The file of the record in a folder of UML files that another tool may change.</summary>
    public const string UmlFileName = ".rac-uml.json";

    /// <summary>The unit of the record of a folder of UML files: every resource of the system.</summary>
    public const string System = "system";

    /// <summary>The fields of an element that a declaration of code can agree with.</summary>
    public static readonly string[] Fields = ["name", "type"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true, NewLine = "\n" };

    private sealed record Document(string Unit, string From, string Rules, Facts Agreed);

    public string Write() => JsonSerializer.Serialize(new Document(Unit, From, Rules.Version, Agreed), Json) + "\n";

    /// <summary>The record of a workspace, or null when it has none: a workspace that was written before RaC kept one.</summary>
    /// <exception cref="InvalidDataException">The file is not a record.</exception>
    public static DesignAgreement? Read(string file)
    {
        if (!File.Exists(file)) return null;
        try
        {
            return JsonSerializer.Deserialize<Document>(File.ReadAllText(file), Json) is { Unit: not null, From: not null, Agreed: not null } document
                ? new(document.Unit, document.From, new(document.Agreed.ToDictionary(pair => pair.Key, pair => new SortedDictionary<string, string>(pair.Value, StringComparer.Ordinal)), StringComparer.Ordinal))
                : throw new InvalidDataException($"{file} is not a record of what the code agrees with: a unit, a language and the agreed fields are expected.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"{file} is not a record of what the code agrees with: {error.Message}", error);
        }
    }

    /// <summary>
    /// The record after a comparison. A declaration that agrees with its element takes the fields that the element has
    /// now. One that does not keeps what it agreed with before, so that the next comparison still tells who moved.
    /// </summary>
    /// <param name="facts">The facts of the designs that the code was compared with.</param>
    /// <param name="disagreeing">The elements that a finding or a proposal names.</param>
    public static DesignAgreement Next(string unit, string from, DesignAgreement? before, ProductProjection projection, Facts facts, IReadOnlySet<string> disagreeing)
    {
        var agreed = new Facts(StringComparer.Ordinal);
        foreach (var element in projection.Symbols.Select(symbol => symbol.Element).Distinct())
        {
            if (!disagreeing.Contains(element)) agreed[element] = Of(facts, element);
            else if (before != null && before.Agreed.TryGetValue(element, out var kept)) agreed[element] = kept;
        }
        return new(unit, from, agreed);
    }

    /// <summary>What UML files hold when RaC writes them: the compared fields of every element that has one.</summary>
    public static DesignAgreement Exported(string from, Facts facts)
    {
        var agreed = new Facts(StringComparer.Ordinal);
        foreach (var element in facts.Keys)
            if (Of(facts, element) is { Count: > 0 } fields) agreed[element] = fields;
        return new(System, from, agreed);
    }

    /// <summary>
    /// The record of UML files after a comparison of some of their resources. An element of those resources that agrees
    /// takes the fields that it has now, and one that is gone leaves the record. One that does not agree keeps what it
    /// agreed with before. The elements of the other resources stay as they were.
    /// </summary>
    /// <param name="resources">The names of the resources that were compared, such as Orders.uml.</param>
    public static DesignAgreement NextFiles(DesignAgreement before, IReadOnlyCollection<string> resources, Facts facts, IReadOnlySet<string> disagreeing)
    {
        bool Compared(string element) => resources.Contains(element[..element.LastIndexOf('#')]);
        var agreed = new Facts(before.Agreed.Where(pair => !Compared(pair.Key) || disagreeing.Contains(pair.Key)).ToDictionary(), StringComparer.Ordinal);
        foreach (var element in facts.Keys.Where(element => Compared(element) && !disagreeing.Contains(element)))
            if (Of(facts, element) is { Count: > 0 } fields) agreed[element] = fields;
        return new(before.Unit, before.From, agreed);
    }

    /// <summary>The compared fields of an element.</summary>
    public static SortedDictionary<string, string> Of(Facts facts, string element) =>
        new(facts.GetValueOrDefault(element)?.Where(field => Fields.Contains(field.Key)).ToDictionary() ?? [], StringComparer.Ordinal);

    /// <summary>The accepted facts, where each element of the record has the fields that the code agreed with.</summary>
    public Facts Over(Facts baseline)
    {
        foreach (var (element, fields) in Agreed)
        {
            if (!baseline.TryGetValue(element, out var known)) baseline[element] = known = new(StringComparer.Ordinal);
            foreach (var field in Fields) known.Remove(field);
            foreach (var (field, value) in fields) known[field] = value;
        }
        return baseline;
    }
}
