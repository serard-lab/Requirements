using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace RaC.Scaffold.Rendering;

/// <summary>Writes JSON and XML files with a serializer, so that no value can break their syntax.</summary>
public static class Manifest
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        // Keeps letters such as é readable. The writer still escapes quotes and control characters.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly XmlWriterSettings XmlOptions = new()
    {
        OmitXmlDeclaration = true,
        Indent = true,
        IndentChars = "  ",
        NewLineChars = "\n",
        NewLineHandling = NewLineHandling.Replace
    };

    public static string Json(JsonNode content) => content.ToJsonString(Options) + "\n";

    /// <summary>An XML file without a declaration, as MSBuild files and solutions are written: two spaces, LF.</summary>
    public static string Xml(XElement content)
    {
        var text = new StringBuilder();
        using (var writer = XmlWriter.Create(text, XmlOptions)) content.Save(writer);
        return text.Append('\n').ToString();
    }
}
