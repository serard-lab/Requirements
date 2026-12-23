using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using ReqIFSharp;

namespace RaC.Interchange.ReqIF;

public enum ReqifSeverity { Error, Warning, Information }

/// <summary>Something that the reader could not read, or read with a loss.</summary>
/// <param name="Code">reqif-read, reqif-schema, reqif-several, reqif-duplicate-id, reqif-type, reqif-attribute, reqif-value, reqif-relation or reqif-formatting.</param>
public sealed record ReqifDiagnostic(string Code, ReqifSeverity Severity, string Message)
{
    /// <summary>The object that the diagnostic is about: its ForeignID, or its IDENTIFIER when it has none.</summary>
    public string? Subject { get; init; }

    public override string ToString() => $"{Severity.ToString().ToLowerInvariant()} {Code}: {Message}";
}

/// <summary>What a ReqIF file holds, in RaC's terms.</summary>
public sealed class ReqifContent
{
    /// <summary>The objects that RaC can compare: those of a RaC type with a ForeignID. Null when the file cannot be read.</summary>
    public RequirementDocument? Document { get; init; }

    /// <summary>
    /// The objects of a RaC type without a ForeignID: a tool created them, and RaC has no ID for them. Their
    /// <see cref="RequirementObject.Id"/> is their ReqIF IDENTIFIER.
    /// </summary>
    public IReadOnlyList<RequirementObject> Unidentified { get; init; } = [];

    public IReadOnlyList<ReqifDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>The tool that wrote the file, as its header says.</summary>
    public string? ToolId { get; init; }

    /// <summary>When the file was created, as its header says, in UTC.</summary>
    public DateTime? CreationTime { get; init; }

    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == ReqifSeverity.Error);
}

/// <summary>
/// Reads a ReqIF file with ReqIFSharp, checked against the ReqIF schema that it holds, and keeps what the RaC profile
/// names (see <see cref="ReqifProfile"/>). Types and attributes are found by their LONG-NAME, objects by their
/// ForeignID. What a tool added, such as its own attributes, is reported once and not read.
/// </summary>
public static class ReqifReader
{
    private static readonly HashSet<string> PlainElements = new(StringComparer.Ordinal) { "div", "p", "br", "span" };

    /// <summary>Reads a .reqif file, or the one that a .reqifz archive holds, by the extension of the path.</summary>
    public static ReqifContent Read(string path) =>
        Read(File.ReadAllBytes(path), Path.GetExtension(path).Equals(".reqifz", StringComparison.OrdinalIgnoreCase));

    public static ReqifContent Read(byte[] bytes, bool archive)
    {
        var diagnostics = new List<ReqifDiagnostic>();
        List<ReqIFSharp.ReqIF> documents;
        try
        {
            var handler = new ValidationEventHandler((_, error) => diagnostics.Add(new("reqif-schema",
                error.Severity == XmlSeverityType.Error ? ReqifSeverity.Error : ReqifSeverity.Warning,
                $"({error.Exception?.LineNumber},{error.Exception?.LinePosition}): {error.Message}")));
            using var stream = new MemoryStream(bytes);
            documents = [.. new ReqIFDeserializer(null!).Deserialize(stream, archive ? SupportedFileExtensionKind.Reqifz : SupportedFileExtensionKind.Reqif, true, handler)];
        }
        catch (Exception error) when (error is XmlException or XmlSchemaException or System.Runtime.Serialization.SerializationException or InvalidOperationException
            or InvalidDataException or ArgumentException or FormatException or NullReferenceException or KeyNotFoundException)
        {
            return new() { Diagnostics = [.. diagnostics, new("reqif-read", ReqifSeverity.Error, $"The file is not a ReqIF document that RaC can read: {error.Message}")] };
        }
        if (diagnostics.Any(diagnostic => diagnostic.Severity == ReqifSeverity.Error)) return new() { Diagnostics = diagnostics };
        if (documents.Count != 1)
            return new() { Diagnostics = [.. diagnostics, new("reqif-several", ReqifSeverity.Error, $"The file holds {documents.Count} ReqIF documents, and RaC reads one per file.")] };

        var reqif = documents[0];
        var content = reqif.CoreContent;
        var objects = new Dictionary<SpecObject, (ObjectRole Role, string? Id, Dictionary<string, string?> Fields)>();
        var reported = new HashSet<string>(StringComparer.Ordinal);
        void Once(string key, ReqifDiagnostic diagnostic)
        {
            if (reported.Add(key)) diagnostics.Add(diagnostic);
        }

        foreach (var specObject in content?.SpecObjects ?? [])
        {
            var typeName = specObject.Type?.LongName;
            if (ReqifProfile.RoleOf(typeName) is not { } role)
            {
                if (typeName != ReqifProfile.ChapterType)
                    Once("type " + typeName, new("reqif-type", ReqifSeverity.Warning, $"The objects of type '{typeName}' are not read: RaC reads the types {ReqifProfile.RequirementType}, {ReqifProfile.VerificationType} and {ReqifProfile.ElementType}."));
                continue;
            }
            string? id = null;
            var fields = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var value in specObject.Values)
            {
                var attribute = value.AttributeDefinition?.LongName;
                if (attribute == ReqifProfile.Location) continue;
                if (attribute == ReqifProfile.ForeignId)
                {
                    id = Text(value)?.Trim() is { Length: > 0 } foreign ? foreign : null;
                    continue;
                }
                if (ReqifProfile.FieldOf(attribute) is not { } field || !ReqifProfile.FieldsOf(role).Contains(field))
                {
                    Once("attribute " + attribute, new("reqif-attribute", ReqifSeverity.Information, $"The attribute '{attribute}' is not read: no field of a {ReqifProfile.TypeOf(role)} is written there."));
                    continue;
                }
                if (value is AttributeValueEnumeration { Values.Count: > 1 })
                {
                    diagnostics.Add(new("reqif-value", ReqifSeverity.Warning, $"{attribute} has {((AttributeValueEnumeration)value).Values.Count} values, and RaC reads one: it is not read.") { Subject = id ?? specObject.Identifier });
                    continue;
                }
                if (value is AttributeValueXHTML xhtml && Formatted(xhtml.TheValue))
                    Once("formatting " + attribute, new("reqif-formatting", ReqifSeverity.Information, $"{attribute} holds formatted text: RaC reads its words, and its formatting is lost."));
                if (Text(value) is not { } text) continue;
                if (!RequirementField.Accepts(field, text))
                {
                    diagnostics.Add(new("reqif-value", ReqifSeverity.Warning, $"{attribute} is '{text}', which is not a {RequirementField.Enumerations[field].Name} of RaC: it is not read.") { Subject = id ?? specObject.Identifier });
                    continue;
                }
                fields[field] = text;
            }
            objects[specObject] = (role, id, fields);
        }

        var duplicates = objects.Values.Where(item => item.Id != null).GroupBy(item => item.Id!, StringComparer.Ordinal).Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
        foreach (var duplicate in duplicates)
            diagnostics.Add(new("reqif-duplicate-id", ReqifSeverity.Error, $"Several objects have the ForeignID {duplicate}: RaC cannot tell which one stands for it.") { Subject = duplicate });
        if (duplicates.Length > 0) return new() { Diagnostics = diagnostics };

        var relations = new Dictionary<SpecObject, List<(string Relation, string Target)>>();
        foreach (var relation in content?.SpecRelations ?? [])
        {
            var name = relation.Type?.LongName;
            if (relation.Source is not { } source || relation.Target is not { } target || name == null) continue;
            if (!objects.TryGetValue(source, out var from) || !objects.TryGetValue(target, out var to) || from.Id == null || to.Id == null)
            {
                diagnostics.Add(new("reqif-relation", ReqifSeverity.Warning, $"A relation '{name}' joins an object that RaC does not read, or one without a ForeignID: it is not read.") { Subject = from.Id ?? source.Identifier });
                continue;
            }
            if (!relations.TryGetValue(source, out var list)) relations[source] = list = [];
            list.Add((name, to.Id));
        }

        // The first heading of a branch is the section of a role; the chapter is the heading below it.
        var chapters = new Dictionary<SpecObject, string>();
        foreach (var specification in content?.Specifications ?? [])
            foreach (var child in specification.Children) Walk(child, "", 0);
        void Walk(SpecHierarchy hierarchy, string chapter, int headings)
        {
            if (hierarchy.Object is { } item)
            {
                if (item.Type?.LongName == ReqifProfile.ChapterType)
                {
                    if (headings++ > 0 && item.Values.FirstOrDefault(value => value.AttributeDefinition?.LongName == ReqifProfile.ChapterName) is { } heading)
                        chapter = Text(heading) ?? chapter;
                }
                else chapters.TryAdd(item, chapter);
            }
            foreach (var child in hierarchy.Children) Walk(child, chapter, headings);
        }

        RequirementObject Make(SpecObject item, string id) => new(objects[item].Role, id,
            RequirementObject.FieldsOf(objects[item].Fields, relations.TryGetValue(item, out var list) ? list : [])) { Chapter = chapters.GetValueOrDefault(item, "") };
        return new()
        {
            Document = new()
            {
                Title = reqif.TheHeader?.Title ?? "",
                Origin = reqif.TheHeader?.SourceToolId ?? "",
                Objects = [.. objects.Where(pair => pair.Value.Id != null).Select(pair => Make(pair.Key, pair.Value.Id!)).OrderBy(item => item.Id, StringComparer.Ordinal)]
            },
            Unidentified = [.. objects.Where(pair => pair.Value.Id == null).Select(pair => Make(pair.Key, pair.Key.Identifier))],
            Diagnostics = diagnostics,
            ToolId = reqif.TheHeader?.ReqIFToolId,
            CreationTime = reqif.TheHeader?.CreationTime.ToUniversalTime()
        };
    }

    // The value of an attribute as text: a string, the words of XHTML, the name of an enumeration value, or a number.
    private static string? Text(AttributeValue value) => value switch
    {
        AttributeValueString text => text.TheValue,
        AttributeValueXHTML xhtml => xhtml.ExtractUnformattedTextFromValue() is { } words ? RequirementField.Normalize(words) : null,
        AttributeValueEnumeration enumeration => enumeration.Values.FirstOrDefault()?.LongName,
        _ => value.ObjectValue is IFormattable formattable ? formattable.ToString(null, CultureInfo.InvariantCulture) : value.ObjectValue?.ToString()
    };

    // Whether XHTML holds more than paragraphs, line breaks and spans: bold, lists, tables, objects.
    private static bool Formatted(string? xhtml)
    {
        if (string.IsNullOrWhiteSpace(xhtml)) return false;
        try
        {
            var root = XElement.Parse($"<root xmlns:xhtml=\"http://www.w3.org/1999/xhtml\">{xhtml}</root>");
            return root.Descendants().Any(element => !PlainElements.Contains(element.Name.LocalName));
        }
        catch (XmlException)
        {
            return true;
        }
    }
}
