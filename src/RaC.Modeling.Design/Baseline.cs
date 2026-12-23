using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace RaC.Modeling.Design;

/// <summary>
/// models/baseline.json: what was accepted the last time a proposal was applied. It holds the fields that a later
/// derivation is compared with, the versions that gave them and the digests of the inputs, and it is committed: the
/// derived files under .rac/models can be deleted and made again from what Git holds.
/// </summary>
/// <param name="Rules">The versions of the rules, of the SysML reader and of the XMI writer that gave the facts.</param>
/// <param name="Sources">The SHA-256 of each input, by path from the root of the workspace.</param>
/// <param name="Facts">The fields of each element, by resource and ID.</param>
/// <param name="Tombstones">The elements that were accepted once and removed since. An ID is never given to something else.</param>
public sealed record Baseline(string Rules, string SysmlReader, string XmiWriter, SortedDictionary<string, string> Sources,
    SortedDictionary<string, SortedDictionary<string, string>> Facts, SortedSet<string> Tombstones)
{
    public const int Schema = 1;

    /// <summary>The file, with LF line ends. The same baseline gives the same bytes.</summary>
    public string Write()
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new() { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteNumber("schema", Schema);
            json.WriteString("rules", Rules);
            json.WriteString("sysmlReader", SysmlReader);
            json.WriteString("xmiWriter", XmiWriter);
            json.WriteStartObject("sources");
            foreach (var (path, digest) in Sources) json.WriteString(path, digest);
            json.WriteEndObject();
            json.WriteStartObject("facts");
            foreach (var (element, fields) in Facts)
            {
                json.WriteStartObject(element);
                foreach (var (field, value) in fields) json.WriteString(field, value);
                json.WriteEndObject();
            }
            json.WriteEndObject();
            json.WriteStartArray("tombstones");
            foreach (var element in Tombstones) json.WriteStringValue(element);
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <exception cref="InvalidDataException">The text is not a baseline of this schema.</exception>
    public static Baseline Read(string path, string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            if (root.GetProperty("schema").GetInt32() != Schema) throw new InvalidDataException($"{path} has schema {root.GetProperty("schema").GetInt32()}, and this RaC reads schema {Schema}.");
            var facts = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
            foreach (var element in root.GetProperty("facts").EnumerateObject()) facts[element.Name] = Strings(element.Value);
            return new(root.GetProperty("rules").GetString()!, root.GetProperty("sysmlReader").GetString()!, root.GetProperty("xmiWriter").GetString()!, Strings(root.GetProperty("sources")), facts,
                new(root.GetProperty("tombstones").EnumerateArray().Select(element => element.GetString()!), StringComparer.Ordinal));
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw new InvalidDataException($"{path} is not a baseline that RaC wrote: {error.Message}", error);
        }
    }

    private static SortedDictionary<string, string> Strings(JsonElement fields)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var field in fields.EnumerateObject()) values[field.Name] = field.Value.GetString() ?? throw new FormatException($"{field.Name} is not a text.");
        return values;
    }
}
