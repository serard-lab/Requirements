using System.Security;
using System.Text;
using ReqIFSharp;
using ReqifFile = ReqIFSharp.ReqIF;

namespace RaC.Interchange.ReqIF;

/// <summary>
/// Writes a requirement document as ReqIF 1.2 with ReqIFSharp: one specification, a chapter per package or
/// specification, the requirements, then the verifications and the elements, and a SpecRelation per relation. Every
/// identifier and every date comes from the document and the time given: the same document gives the same bytes.
/// </summary>
public static class ReqifWriter
{
    /// <summary>The document as a file: .reqif, or a .reqifz archive that holds it.</summary>
    /// <param name="asOf">The CREATION-TIME and every LAST-CHANGE of the file, in UTC.</param>
    /// <exception cref="ArgumentException">A relation names an object that is not in the document.</exception>
    public static byte[] Write(RequirementDocument document, DateTime asOf, bool archive = false)
    {
        var reqif = Build(document, asOf);
        using var stream = new MemoryStream();
        new ReqIFSerializer().Serialize([reqif], stream, SupportedFileExtensionKind.Reqif);
        // The serializer ends lines as the platform does. A reader of XML reads CR LF as LF: write LF everywhere.
        var written = stream.ToArray();
        var preamble = Encoding.UTF8.GetPreamble();
        var bom = written.AsSpan().StartsWith(preamble);
        byte[] file = [.. bom ? preamble : [], .. Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bom ? written[preamble.Length..] : written).Replace("\r\n", "\n"))];
        return archive ? Archive(file, Entry(document.Title), reqif.TheHeader.CreationTime) : file;
    }

    /// <summary>The name of the file inside an archive: the title, with what a file name cannot hold as a dash.</summary>
    public static string Entry(string title)
    {
        var name = new string([.. title.Select(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' ? character : '-')]);
        return (name.Trim('-', '.') is { Length: > 0 } trimmed ? trimmed : "requirements") + ".reqif";
    }

    // A .reqifz is a zip archive. The entry carries the time of the document, not the time of the write.
    private static byte[] Archive(byte[] file, string entry, DateTime time)
    {
        using var stream = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            var item = zip.CreateEntry(entry, System.IO.Compression.CompressionLevel.Optimal);
            item.LastWriteTime = new DateTimeOffset(DateTime.SpecifyKind(time, DateTimeKind.Utc));
            using var content = item.Open();
            content.Write(file);
        }
        return stream.ToArray();
    }

    /// <summary>The ReqIFSharp objects of the document, before they are written.</summary>
    public static ReqifFile Build(RequirementDocument document, DateTime asOf)
    {
        var time = asOf.Kind == DateTimeKind.Utc ? asOf : asOf.ToUniversalTime();
        var ids = document.Objects.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var item in document.Objects)
            foreach (var (relation, target) in item.Relations())
                if (!ids.Contains(target)) throw new ArgumentException($"{item.Id} {relation} {target}, which the document does not hold.", nameof(document));

        var reqif = ReqifFile.Create(document.Title, null!);
        reqif.Lang = "en";
        var header = reqif.TheHeader;
        header.Identifier = "rac-header";
        header.CreationTime = time;
        header.ReqIFToolId = ReqifProfile.ToolId;
        header.ReqIFVersion = "1.0";
        header.SourceToolId = document.Origin.Length == 0 ? "RaC" : $"RaC ({document.Origin})";
        header.Title = document.Title;
        header.Comment = "Written by RaC. RaC reads back ReqIF.ForeignID, the fields of the RaC types and the relations: see SUPPORT.md of RaC.Interchange.ReqIF.";
        var content = reqif.CoreContent;
        var used = new HashSet<string>(StringComparer.Ordinal);
        T Named<T>(T element, string what, string id) where T : Identifiable
        {
            var identifier = ReqifProfile.Identifier(what, id);
            for (var number = 2; !used.Add(identifier); number++) identifier = ReqifProfile.Identifier(what, $"{id}-{number}");
            element.Identifier = identifier;
            element.LastChange = time;
            return element;
        }

        // ---- Datatypes ----

        var text = Named(content.CreateDatatypeDefinitionString("RaC String", 32000), "datatype", "string");
        var xhtml = Named(content.CreateDatatypeDefinitionXHTML("RaC XHTML"), "datatype", "xhtml");
        var enumerations = new Dictionary<string, (DatatypeDefinitionEnumeration Type, Dictionary<string, EnumValue> Values)>(StringComparer.Ordinal);
        foreach (var (field, type) in RequirementField.Enumerations)
        {
            var enumeration = Named(content.CreateDatatypeDefinitionEnumeration($"RaC {type.Name}"), "datatype", type.Name);
            var values = new Dictionary<string, EnumValue>(StringComparer.Ordinal);
            foreach (var name in Enum.GetNames(type))
                values[name] = Named(enumeration.CreateEnumValue(name, Convert.ToInt64(Enum.Parse(type, name)), ""), "value", $"{type.Name}-{name}");
            enumerations[field] = (enumeration, values);
        }

        // ---- Types ----

        var types = new Dictionary<ObjectRole, (SpecObjectType Type, Dictionary<string, AttributeDefinition> Attributes)>();
        foreach (var role in Enum.GetValues<ObjectRole>())
        {
            var type = Named(content.CreateSpecObjectType(ReqifProfile.TypeOf(role)), "type", role.ToString());
            var attributes = new Dictionary<string, AttributeDefinition>(StringComparer.Ordinal)
            {
                [ReqifProfile.ForeignId] = Named(type.CreateAttributeDefinition(text, ReqifProfile.ForeignId), "attribute", $"{role}-foreign-id")
            };
            foreach (var field in ReqifProfile.FieldsOf(role))
            {
                var name = ReqifProfile.Attributes[field];
                attributes[field] = Named<AttributeDefinition>(
                    enumerations.TryGetValue(field, out var enumeration) ? type.CreateAttributeDefinition(enumeration.Type, name, false)
                    : ReqifProfile.IsXhtml(field) ? type.CreateAttributeDefinition(xhtml, name)
                    : type.CreateAttributeDefinition(text, name), "attribute", $"{role}-{field}");
            }
            attributes[ReqifProfile.Location] = Named(type.CreateAttributeDefinition(text, ReqifProfile.Location), "attribute", $"{role}-location");
            types[role] = (type, attributes);
        }
        var chapterType = Named(content.CreateSpecObjectType(ReqifProfile.ChapterType), "type", "chapter");
        var chapterName = Named(chapterType.CreateAttributeDefinition(text, ReqifProfile.ChapterName), "attribute", "chapter-name");
        var specificationType = Named(content.CreateSpecificationType(ReqifProfile.SpecificationType), "type", "specification");
        var relationTypes = new Dictionary<string, SpecRelationType>(StringComparer.Ordinal);
        foreach (var relation in document.Objects.SelectMany(item => item.Relations()).Select(pair => pair.Relation).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            relationTypes[relation] = Named(content.CreateSpecRelationType(relation), "relation-type", relation);

        // ---- Objects ----

        var objects = new Dictionary<string, SpecObject>(StringComparer.Ordinal);
        foreach (var item in document.Objects.OrderBy(item => item.Role).ThenBy(item => item.Id, StringComparer.Ordinal))
        {
            var (type, attributes) = types[item.Role];
            var specObject = Named(content.CreateSpecObject(type, null!), "object", item.Id);
            specObject.CreateAttributeValue((AttributeDefinitionString)attributes[ReqifProfile.ForeignId], item.Id);
            foreach (var field in ReqifProfile.FieldsOf(item.Role))
            {
                if (item[field] is not { } value) continue;
                switch (attributes[field])
                {
                    case AttributeDefinitionEnumeration enumeration:
                        if (!enumerations[field].Values.TryGetValue(value, out var member))
                            throw new ArgumentException($"{item.Id}: {value} is not a {RequirementField.Enumerations[field].Name}.", nameof(document));
                        specObject.CreateAttributeValue(enumeration, [member]);
                        break;
                    case AttributeDefinitionXHTML definition:
                        specObject.CreateAttributeValue(definition, Xhtml(value));
                        break;
                    case AttributeDefinitionString definition:
                        specObject.CreateAttributeValue(definition, value);
                        break;
                }
            }
            if (item.Location != null) specObject.CreateAttributeValue((AttributeDefinitionString)attributes[ReqifProfile.Location], item.Location);
            objects[item.Id] = specObject;
        }
        foreach (var item in document.Objects.OrderBy(item => item.Id, StringComparer.Ordinal))
            foreach (var (relation, target) in item.Relations().OrderBy(pair => pair.Relation, StringComparer.Ordinal).ThenBy(pair => pair.Target, StringComparer.Ordinal))
                Named(content.CreateSpecRelation(relationTypes[relation], objects[item.Id], objects[target], null!), "relation", $"{item.Id}-{relation}-{target}");

        // ---- The specification: a chapter per package or specification, the requirements, then the rest ----

        var specification = Named(content.CreateSpecification(specificationType, document.Title), "specification", document.Title);
        var node = 0;
        SpecHierarchy Node(SpecHierarchy hierarchy)
        {
            hierarchy.Identifier = $"rac-node-{++node}";
            hierarchy.LastChange = time;
            return hierarchy;
        }
        SpecObject Heading(string id, string title)
        {
            var heading = Named(content.CreateSpecObject(chapterType, null!), "chapter", id);
            heading.CreateAttributeValue(chapterName, title);
            return heading;
        }
        // A section per role, then a chapter per package or specification. An object outside any chapter is in its section.
        foreach (var role in Enum.GetValues<ObjectRole>())
        {
            var members = document.Objects.Where(item => item.Role == role).ToArray();
            if (members.Length == 0) continue;
            var section = Node(specification.AddChild(Heading(role.ToString(), role switch
            {
                ObjectRole.Requirement => "Requirements",
                ObjectRole.Verification => "Verifications",
                _ => "Elements"
            })));
            foreach (var chapter in members.GroupBy(item => item.Chapter, StringComparer.Ordinal).OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                var parent = chapter.Key.Length == 0 ? section : Node(section.AddChild(Heading($"{role}-{chapter.Key}", chapter.Key)));
                foreach (var item in chapter.OrderBy(item => item.Id, StringComparer.Ordinal)) Node(parent.AddChild(objects[item.Id]));
            }
        }
        return reqif;
    }

    /// <summary>Plain text as the XHTML of a ReqIF value: one div, with the characters that XML reserves escaped.</summary>
    public static string Xhtml(string text) => $"<xhtml:div xmlns:xhtml=\"http://www.w3.org/1999/xhtml\">{SecurityElement.Escape(text)}</xhtml:div>";
}
