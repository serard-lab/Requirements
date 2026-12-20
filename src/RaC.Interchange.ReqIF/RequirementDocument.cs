using RaC.Sdk;

namespace RaC.Interchange.ReqIF;

/// <summary>What an object of a requirement document stands for.</summary>
public enum ObjectRole
{
    /// <summary>A requirement: a RaC.Sdk requirement class, or a SysML requirement usage.</summary>
    Requirement,

    /// <summary>What verifies a requirement: a criterion of a specification, or a SysML verification case.</summary>
    Verification,

    /// <summary>What a relation names besides those two, such as the feature or the action that satisfies a requirement.</summary>
    Element
}

/// <summary>
/// The fields of an object, by the names that both paths of RaC give them. A field that a source does not state is
/// absent, which is not the same as an empty value. The fields of relations are written <c>→</c> and the name of the
/// relation, such as <c>→satisfies</c>, and hold the IDs of the targets, sorted and separated by spaces: a relation is
/// a field of the object that declares it, and is compared as one.
/// </summary>
public static class RequirementField
{
    public const string Name = "name", Text = "text", ShortName = "shortName", Kind = "kind", Quality = "quality",
        Level = "level", Priority = "priority", Status = "status", Version = "version", Rationale = "rationale";

    /// <summary>What begins the field of a relation.</summary>
    public const string RelationPrefix = "→";

    /// <summary>The fields that are not relations, in the order in which a document shows them.</summary>
    public static IReadOnlyList<string> All { get; } = [Name, ShortName, Text, Kind, Quality, Level, Priority, Status, Version, Rationale];

    /// <summary>
    /// The fields whose values are a closed vocabulary: RaC.Sdk's enumeration of the same meaning, by the names of its
    /// members. A SysML requirement and a C# one use the same names.
    /// </summary>
    public static IReadOnlyDictionary<string, Type> Enumerations { get; } = new Dictionary<string, Type>(StringComparer.Ordinal)
    {
        [Kind] = typeof(Sdk.Kind), [Quality] = typeof(Sdk.Quality), [Level] = typeof(Sdk.Level), [Priority] = typeof(Sdk.Priority), [Status] = typeof(Lifecycle)
    };

    /// <summary>The field that holds the targets of a relation.</summary>
    public static string Of(string relation) => RelationPrefix + relation;

    public static bool IsRelation(string field) => field.StartsWith(RelationPrefix, StringComparison.Ordinal);

    /// <summary>The relation that a field holds, or null for a field that is not one.</summary>
    public static string? RelationOf(string field) => IsRelation(field) ? field[RelationPrefix.Length..] : null;

    /// <summary>Whether a value is one of the members of the enumeration of a field. A field without one takes any value.</summary>
    public static bool Accepts(string field, string value) =>
        !Enumerations.TryGetValue(field, out var type) || Enum.GetNames(type).Contains(value, StringComparer.Ordinal);

    /// <summary>
    /// The value that is compared: text with its runs of white space as one space, and without the space at both ends.
    /// A line break that a tool adds or removes is no change.
    /// </summary>
    public static string Normalize(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>One object of a requirement document.</summary>
/// <param name="Id">The persistent ID that RaC gives the object, such as <c>SAGA:REQ-006</c>. It is never a name.</param>
/// <param name="Fields">See <see cref="RequirementField"/>.</param>
public sealed record RequirementObject(ObjectRole Role, string Id, IReadOnlyDictionary<string, string> Fields)
{
    /// <summary>The chapter that the object is shown in: the package of a SysML element, or the specification of a C# one.</summary>
    public string Chapter { get; init; } = "";

    /// <summary>Where the object is declared, as file(line,column), when RaC wrote the document. Never compared.</summary>
    public string? Location { get; init; }

    public string? this[string field] => Fields.TryGetValue(field, out var value) ? value : null;

    /// <summary>The relations that the object declares, as (relation, target).</summary>
    public IEnumerable<(string Relation, string Target)> Relations() =>
        Fields.Where(pair => RequirementField.IsRelation(pair.Key))
            .SelectMany(pair => pair.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(target => (RequirementField.RelationOf(pair.Key)!, target)));

    /// <summary>The fields of an object, with those of its relations built from (relation, target) pairs.</summary>
    public static SortedDictionary<string, string> FieldsOf(IEnumerable<KeyValuePair<string, string?>> fields, IEnumerable<(string Relation, string Target)> relations)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (field, value) in fields)
            if (value != null) result[field] = value;
        foreach (var group in relations.GroupBy(relation => relation.Relation, StringComparer.Ordinal))
            result[RequirementField.Of(group.Key)] = string.Join(' ', group.Select(relation => relation.Target).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        return result;
    }
}

/// <summary>
/// The requirements of a C# specification or of a SysML system, with what verifies and what satisfies them, in terms
/// that belong to neither: what RaC writes as ReqIF and reads back.
/// </summary>
public sealed class RequirementDocument
{
    /// <summary>The title of the document, such as the prefix of a specification or the name of a system.</summary>
    public required string Title { get; init; }

    /// <summary>Where the objects come from, such as csharp or sysml. Written in the header, never compared.</summary>
    public string Origin { get; init; } = "";

    /// <summary>The objects, in the order of their IDs.</summary>
    public IReadOnlyList<RequirementObject> Objects { get; init; } = [];

    public RequirementObject? this[string id] => Objects.FirstOrDefault(candidate => candidate.Id == id);
}
