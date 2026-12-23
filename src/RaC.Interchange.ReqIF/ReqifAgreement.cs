using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace RaC.Interchange.ReqIF;

/// <summary>
/// What a ReqIF file and RaC last agreed on: the document that RaC exported, or that an applied inspection accepted
/// (see <see cref="ReqifComparison.Agree"/>), and the creation time of that file. It is the first of the three sides
/// that <see cref="ReqifComparison"/> compares. A baseline cannot stand for it: the baseline moves when the source
/// changes, and the file does not. It is committed with the source. The same agreement gives the same bytes.
/// </summary>
public sealed record ReqifAgreement(RequirementDocument Document, DateTime AsOf)
{
    public const string FileName = ".rac-reqif.json";
    public const int Schema = 1;

    public string Write()
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new() { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteNumber("schema", Schema);
            json.WriteString("profile", ReqifProfile.Version);
            json.WriteString("title", Document.Title);
            json.WriteString("origin", Document.Origin);
            json.WriteString("asOf", AsOf.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            json.WriteStartObject("objects");
            foreach (var item in Document.Objects.OrderBy(item => item.Id, StringComparer.Ordinal))
            {
                json.WriteStartObject(item.Id);
                json.WriteString("role", item.Role.ToString().ToLowerInvariant());
                if (item.Chapter.Length > 0) json.WriteString("chapter", item.Chapter);
                foreach (var (field, value) in item.Fields.OrderBy(pair => pair.Key, StringComparer.Ordinal)) json.WriteString(field, value);
                json.WriteEndObject();
            }
            json.WriteEndObject();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <exception cref="InvalidDataException">The text is not an agreement of this schema.</exception>
    public static ReqifAgreement Read(string path, string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.GetProperty("schema").GetInt32() != Schema) throw new InvalidDataException($"{path} has schema {root.GetProperty("schema").GetInt32()}, and this RaC reads schema {Schema}.");
            var objects = new List<RequirementObject>();
            foreach (var item in root.GetProperty("objects").EnumerateObject())
            {
                var fields = new SortedDictionary<string, string>(StringComparer.Ordinal);
                string? role = null, chapter = null;
                foreach (var property in item.Value.EnumerateObject())
                    switch (property.Name)
                    {
                        case "role": role = property.Value.GetString(); break;
                        case "chapter": chapter = property.Value.GetString(); break;
                        default: fields[property.Name] = property.Value.GetString() ?? ""; break;
                    }
                if (!Enum.TryParse<ObjectRole>(role, ignoreCase: true, out var parsed)) throw new InvalidDataException($"{path}: {item.Name} has no role that RaC knows: '{role}'.");
                objects.Add(new(parsed, item.Name, fields) { Chapter = chapter ?? "" });
            }
            var asOf = DateTime.Parse(root.GetProperty("asOf").GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            return new(new() { Title = root.GetProperty("title").GetString() ?? "", Origin = root.GetProperty("origin").GetString() ?? "", Objects = objects }, asOf);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"{path} is not a record of what a ReqIF file agreed with: {error.Message}", error);
        }
    }
}
