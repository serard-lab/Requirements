using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace RaC.Interchange.Uml;

/// <summary>
/// Writes and reads a UML resource as XMI 2.5.1, with the namespaces of the OMG specifications. A reference is always
/// an XML element: xmi:idref inside the file, href to another one. The same model gives the same bytes: the order of
/// the XML never depends on how the model was built.
/// </summary>
public static class Xmi
{
    public const string XmiNamespace = "http://www.omg.org/spec/XMI/20131001";
    public const string UmlNamespace = "http://www.omg.org/spec/UML/20161101";

    /// <summary>Raised whenever the bytes that the writer gives for a model change.</summary>
    public const string Version = "1.0.0";

    private static readonly XNamespace XmiNs = XmiNamespace, UmlNs = UmlNamespace;

    // The properties in the order they are written: what describes the element, what it points to, then what it owns.
    private static readonly string[] Order =
    [
        "ownedComment", "body", "language", "annotatedElement", "packageImport", "importedPackage", "generalization", "general", "interfaceRealization", "contract",
        "realization", "realizingClassifier", "client", "supplier", "conveyed", "informationSource", "informationTarget", "type", "lowerValue", "upperValue",
        "defaultValue", "ownedAttribute", "ownedOperation", "ownedParameter", "ownedLiteral", "nestedClassifier", "ownedBehavior", "packagedElement",
        // What a behavior holds: the states of a state machine and its transitions, the lifelines and messages of an interaction.
        "operation", "source", "target", "trigger", "event", "guard", "specification", "region", "subvertex", "transition",
        "covered", "message", "signature", "sendEvent", "receiveEvent", "lifeline", "fragment",
        // What a state performs, and what an activity holds: its nodes, the behavior that an action calls, its flows.
        "entry", "doActivity", "exit", "behavior", "node", "edge"
    ];

    // The properties that point to elements. A tool may write one as an XML attribute that holds IDs.
    private static readonly HashSet<string> Pointers =
        ["annotatedElement", "importedPackage", "general", "contract", "realizingClassifier", "client", "supplier", "conveyed", "informationSource", "informationTarget", "type",
         "operation", "source", "target", "event", "covered", "message", "signature", "sendEvent", "receiveEvent", "behavior"];

    // The values that are written as an XML element, because they are texts of any length.
    private static readonly HashSet<string> Texts = ["body", "language"];

    private static readonly XmlWriterSettings Settings = new() { OmitXmlDeclaration = true, Indent = true, IndentChars = "  ", NewLineChars = "\n", NewLineHandling = NewLineHandling.Replace };

    /// <summary>The file of a resource: UTF-8, LF, two spaces.</summary>
    /// <exception cref="InvalidDataException">Two elements have the same ID, or an ID or a name of a property cannot be written.</exception>
    public static string Write(UmlResource resource)
    {
        resource.Elements();
        var root = new XElement(XmiNs + "XMI", new XAttribute(XNamespace.Xmlns + "xmi", XmiNamespace), new XAttribute(XNamespace.Xmlns + "uml", UmlNamespace),
            Element(resource.Root, UmlNs + resource.Root.Metaclass));
        var text = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
        using (var writer = XmlWriter.Create(text, Settings)) root.Save(writer);
        return text.Append('\n').ToString();
    }

    private static XElement Element(UmlElement element, XName name)
    {
        try
        {
            XmlConvert.VerifyNCName(element.Id);
        }
        catch (XmlException)
        {
            throw new InvalidDataException($"'{element.Id}' cannot be an xmi:id: it must start with a letter or _ and hold only letters, digits, '.', '-' and '_'.");
        }
        var xml = new XElement(name);
        if (element.Owner != null) xml.Add(new XAttribute(XmiNs + "type", $"uml:{element.Metaclass}"));
        xml.Add(new XAttribute(XmiNs + "id", element.Id));
        if (element.Name != null) xml.Add(new XAttribute("name", element.Name));
        foreach (var (property, value) in element.Values)
            if (property != "name" && !Texts.Contains(property)) xml.Add(new XAttribute(property, value));

        var content = new List<(int Rank, string Property, XElement Xml)>();
        foreach (var (property, value) in element.Values)
            if (Texts.Contains(property)) content.Add((Rank(property), property, new XElement(property, value)));
        foreach (var (property, target) in element.References)
            content.Add((Rank(property), property, new XElement(property, target.Resource == null ? new XAttribute(XmiNs + "idref", target.Id) : new XAttribute("href", $"{target.Resource}#{target.Id}"))));
        foreach (var child in element.Children) content.Add((Rank(child.Role!), child.Role!, Element(child, child.Role!)));
        // A stable sort: the elements of one property keep the order of the model.
        xml.Add(content.OrderBy(item => item.Rank).ThenBy(item => item.Rank == Order.Length ? item.Property : "", StringComparer.Ordinal).Select(item => item.Xml));
        return xml;
    }

    private static int Rank(string property) => Array.IndexOf(Order, property) is >= 0 and var rank ? rank : Order.Length;

    /// <summary>Reads a file that holds one root package.</summary>
    /// <param name="name">The file, such as Orders.uml, as other resources point to it.</param>
    /// <exception cref="InvalidDataException">The file is not XMI of the subset, with the line of what cannot be read. Nothing of it is kept, so nothing can be lost by writing it again.</exception>
    public static UmlResource Read(string name, string text)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(text, LoadOptions.SetLineInfo);
        }
        catch (XmlException error)
        {
            throw new InvalidDataException($"{name} is not XML: {error.Message}", error);
        }
        var root = document.Root!;
        var packages = (root.Name == XmiNs + "XMI" ? root.Elements() : [root]).ToArray();
        if (packages.Length != 1 || packages[0].Name.Namespace != UmlNs)
            throw new InvalidDataException($"{name}{Line(root)}: one root element of UML {UmlNamespace} is expected{(packages.Length == 1 ? $", not {packages[0].Name}" : $", not {packages.Length} elements")}.");
        return new(name, Read(name, packages[0], packages[0].Name.LocalName));
    }

    private static UmlElement Read(string file, XElement xml, string metaclass)
    {
        var id = xml.Attribute(XmiNs + "id")?.Value ?? throw new InvalidDataException($"{file}{Line(xml)}: {xml.Name.LocalName} has no xmi:id.");
        var element = new UmlElement(metaclass, id);
        foreach (var attribute in xml.Attributes())
        {
            if (attribute.IsNamespaceDeclaration || attribute.Name.Namespace == XmiNs) continue;
            if (attribute.Name.Namespace != XNamespace.None) throw new InvalidDataException($"{file}{Line(xml)}: the attribute {attribute.Name} is not of UML.");
            if (Pointers.Contains(attribute.Name.LocalName))
                foreach (var target in attribute.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)) element.Refer(attribute.Name.LocalName, new(null, target));
            else element.Set(attribute.Name.LocalName, attribute.Value);
        }
        foreach (var child in xml.Elements())
        {
            var property = child.Name.LocalName;
            if (child.Name.Namespace != XNamespace.None)
                throw new InvalidDataException($"{file}{Line(child)}: {child.Name} is outside the subset of UML that RaC reads. RaC does not rewrite a file that holds it, since that would lose it.");
            if (child.Attribute(XmiNs + "idref") is { } local) element.Refer(property, new(null, local.Value));
            else if (child.Attribute("href") is { } href)
            {
                var at = href.Value.LastIndexOf('#');
                if (at <= 0 || at == href.Value.Length - 1) throw new InvalidDataException($"{file}{Line(child)}: the href '{href.Value}' is not a file or a URI, then #, then an ID.");
                element.Refer(property, new(href.Value[..at], href.Value[(at + 1)..]));
            }
            else if (child.Attribute(XmiNs + "type") is { } type)
            {
                if (!type.Value.StartsWith("uml:", StringComparison.Ordinal)) throw new InvalidDataException($"{file}{Line(child)}: the type {type.Value} is not of UML.");
                element.Add(property, Read(file, child, type.Value[4..]));
            }
            else if (Texts.Contains(property) && !child.HasElements) element.Set(property, child.Value);
            else throw new InvalidDataException($"{file}{Line(child)}: {property} has neither an xmi:type, an xmi:idref nor an href, so it cannot be read.");
        }
        return element;
    }

    private static string Line(XElement xml) => xml is IXmlLineInfo info && info.HasLineInfo() ? $"({info.LineNumber},{info.LinePosition})" : "";
}
