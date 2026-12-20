using System.Text;

namespace RaC.Interchange.ReqIF;

/// <summary>
/// The names that RaC gives to what it writes in ReqIF, and reads back by: the attributes, the types of objects and
/// of relations. A tool may give new identifiers to everything when it saves a file: RaC matches types and attributes
/// by their LONG-NAME, and objects by <see cref="ForeignId"/>, never by an identifier or a name.
/// </summary>
public static class ReqifProfile
{
    /// <summary>The version of the profile. A file says which one wrote it, in REQ-IF-TOOL-ID.</summary>
    public const string Version = "1.0.0";

    public const string ToolId = "RaC ReqIF profile " + Version;

    /// <summary>The attributes that the ReqIF Implementor Forum names, which most tools map by themselves.</summary>
    public const string ForeignId = "ReqIF.ForeignID", ChapterName = "ReqIF.ChapterName";

    /// <summary>Where RaC read the object. Written for a person, never read back.</summary>
    public const string Location = "RaC.Location";

    public const string RequirementType = "RaC Requirement", VerificationType = "RaC Verification", ElementType = "RaC Element",
        ChapterType = "RaC Chapter", SpecificationType = "RaC Specification";

    /// <summary>The attribute of each field, by its LONG-NAME.</summary>
    public static IReadOnlyDictionary<string, string> Attributes { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [RequirementField.Name] = "ReqIF.Name", [RequirementField.Text] = "ReqIF.Text", [RequirementField.ShortName] = "RaC.ShortName",
        [RequirementField.Kind] = "RaC.Kind", [RequirementField.Quality] = "RaC.Quality", [RequirementField.Level] = "RaC.Level",
        [RequirementField.Priority] = "RaC.Priority", [RequirementField.Status] = "RaC.Status", [RequirementField.Version] = "RaC.Version",
        [RequirementField.Rationale] = "RaC.Rationale"
    };

    /// <summary>The field of an attribute, by its LONG-NAME, or null for one that RaC does not read.</summary>
    public static string? FieldOf(string? attribute) => Attributes.FirstOrDefault(pair => pair.Value == attribute).Key;

    /// <summary>The fields that each role has. A requirement has them all.</summary>
    public static IReadOnlyList<string> FieldsOf(ObjectRole role) => role switch
    {
        ObjectRole.Requirement => RequirementField.All,
        ObjectRole.Verification => [RequirementField.Name, RequirementField.ShortName, RequirementField.Text],
        _ => [RequirementField.Name]
    };

    /// <summary>The fields written as XHTML, which tools show as formatted text. The others are plain strings or enumerations.</summary>
    public static bool IsXhtml(string field) => field is RequirementField.Text;

    public static string TypeOf(ObjectRole role) => role switch
    {
        ObjectRole.Requirement => RequirementType,
        ObjectRole.Verification => VerificationType,
        _ => ElementType
    };

    /// <summary>The role of a type of object, by its LONG-NAME, or null for a chapter or a type that RaC did not write.</summary>
    public static ObjectRole? RoleOf(string? type) => type switch
    {
        RequirementType => ObjectRole.Requirement,
        VerificationType => ObjectRole.Verification,
        ElementType => ObjectRole.Element,
        _ => null
    };

    /// <summary>
    /// An identifier that ReqIF accepts (an xsd:ID): <c>rac-</c>, what the element is, and the ID that RaC gives it,
    /// with each character that an xsd:ID refuses, such as the colon of <c>SAGA:REQ-006</c>, written as a dot. Two IDs
    /// that differ by such characters alone are told apart by the writer, which numbers the second.
    /// </summary>
    public static string Identifier(string what, string id)
    {
        var text = new StringBuilder("rac-").Append(what).Append('-');
        foreach (var character in id) text.Append(char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' ? character : '.');
        return text.ToString();
    }
}
