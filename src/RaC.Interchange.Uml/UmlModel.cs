namespace RaC.Interchange.Uml;

/// <summary>What a property of an element points to, in its own resource or in another one.</summary>
/// <param name="Resource">Null for the resource of the element; else the file of the other resource, such as Contracts.uml, or the URI of a library.</param>
public sealed record UmlReference(string? Resource, string Id)
{
    public override string ToString() => Resource == null ? Id : $"{Resource}#{Id}";
}

/// <summary>
/// An element of a UML model: its metaclass, its ID, its values, what it points to and what it owns. RaC keeps the
/// elements in this one shape instead of one class per metaclass, so that two models compare field by field.
/// <see cref="Uml"/> makes the elements that RaC derives.
/// </summary>
public sealed class UmlElement
{
    private readonly List<UmlElement> children = [];
    private readonly List<(string Property, UmlReference Target)> references = [];

    /// <param name="metaclass">The name in the UML metamodel, such as Component, without the uml: prefix.</param>
    /// <param name="id">The xmi:id: unique in its resource, and the same for the same source at every derivation.</param>
    public UmlElement(string metaclass, string id, string? name = null)
    {
        Metaclass = metaclass;
        Id = id;
        if (name != null) Values["name"] = name;
    }

    public string Metaclass { get; }
    public string Id { get; }
    public UmlElement? Owner { get; private set; }

    /// <summary>The property of the owner that holds the element, such as packagedElement or ownedAttribute. Null for a root.</summary>
    public string? Role { get; private set; }

    /// <summary>The properties with a plain value, such as name, visibility, direction or isConjugated, by name.</summary>
    public SortedDictionary<string, string> Values { get; } = new(StringComparer.Ordinal);

    /// <summary>The properties that point to other elements, in the order they were given.</summary>
    public IReadOnlyList<(string Property, UmlReference Target)> References => references;

    public IReadOnlyList<UmlElement> Children => children;

    public string? Name => Values.GetValueOrDefault("name");

    /// <summary>The value of a property, or null.</summary>
    public string? this[string property] => Values.GetValueOrDefault(property);

    /// <summary>Owns an element through a property, and returns the owner.</summary>
    public UmlElement Add(string role, UmlElement child)
    {
        if (child.Owner != null) throw new InvalidOperationException($"{child.Id} already belongs to {child.Owner.Id}.");
        (child.Owner, child.Role) = (this, role);
        children.Add(child);
        return this;
    }

    /// <summary>Gives a property a value, or none for null, and returns the element.</summary>
    public UmlElement Set(string property, string? value)
    {
        if (value == null) Values.Remove(property);
        else Values[property] = value;
        return this;
    }

    /// <summary>Points a property to an element, and returns this one.</summary>
    public UmlElement Refer(string property, UmlReference target)
    {
        references.Add((property, target));
        return this;
    }

    /// <summary>The elements that a property owns.</summary>
    public IEnumerable<UmlElement> Owned(string role) => children.Where(child => child.Role == role);

    /// <summary>What a property points to.</summary>
    public IEnumerable<UmlReference> Targets(string property) => references.Where(reference => reference.Property == property).Select(reference => reference.Target);

    /// <summary>The element and everything that it owns, owners first.</summary>
    public IEnumerable<UmlElement> Descendants() => children.SelectMany(child => child.Descendants()).Prepend(this);

    public override string ToString() => $"{Metaclass} {Id}{(Name == null ? "" : $" {Name}")}";
}

/// <summary>One XMI file: a root package and everything in it.</summary>
/// <param name="Name">The file, such as Orders.uml. Other resources point to it by this name.</param>
public sealed record UmlResource(string Name, UmlElement Root)
{
    /// <summary>The elements by ID.</summary>
    /// <exception cref="InvalidDataException">Two elements have the same ID.</exception>
    public IReadOnlyDictionary<string, UmlElement> Elements()
    {
        var elements = new Dictionary<string, UmlElement>(StringComparer.Ordinal);
        foreach (var element in Root.Descendants())
            if (!elements.TryAdd(element.Id, element)) throw new InvalidDataException($"{Name} has two elements with the ID {element.Id}: {elements[element.Id]} and {element}.");
        return elements;
    }
}

/// <summary>Makes the elements of the subset of UML 2.5.1 that RaC derives and reads.</summary>
public static class Uml
{
    /// <summary>The primitive types of UML, in the library that the specification publishes. Every UML tool holds it.</summary>
    public const string PrimitiveTypes = "http://www.omg.org/spec/UML/20161101/PrimitiveTypes.xmi";

    public static UmlReference Primitive(string name) => new(PrimitiveTypes, name);

    public static UmlElement Package(string id, string name) => new("Package", id, name);
    public static UmlElement Model(string id, string name) => new("Model", id, name);
    public static UmlElement DataType(string id, string name) => new("DataType", id, name);
    public static UmlElement Enumeration(string id, string name) => new("Enumeration", id, name);
    public static UmlElement Literal(string id, string name) => new("EnumerationLiteral", id, name);
    public static UmlElement Interface(string id, string name) => new("Interface", id, name);
    public static UmlElement Component(string id, string name) => new("Component", id, name);
    public static UmlElement Actor(string id, string name) => new("Actor", id, name);

    public static UmlElement PackageImport(string id, UmlReference package) => new UmlElement("PackageImport", id).Refer("importedPackage", package);

    public static UmlElement Property(string id, string name, UmlReference type) => new UmlElement("Property", id, name).Refer("type", type);

    /// <summary>A port, typed by the interface that it provides, or that it requires when it is conjugated.</summary>
    public static UmlElement Port(string id, string name, UmlReference type, bool conjugated) =>
        new UmlElement("Port", id, name).Set("aggregation", "composite").Set("isConjugated", conjugated ? "true" : null).Refer("type", type);

    public static UmlElement Operation(string id, string name) => new("Operation", id, name);

    /// <param name="direction">in, out, inout or return.</param>
    public static UmlElement Parameter(string id, string name, string direction, UmlReference type) =>
        new UmlElement("Parameter", id, name).Set("direction", direction).Refer("type", type);

    public static UmlElement Generalization(string id, UmlReference general) => new UmlElement("Generalization", id).Refer("general", general);

    /// <summary>The client needs the supplier: an interface that uses another one requires it where the first is provided.</summary>
    public static UmlElement Usage(string id, UmlReference client, UmlReference supplier) => new UmlElement("Usage", id).Refer("client", client).Refer("supplier", supplier);

    public static UmlElement InformationFlow(string id, string? name, UmlReference conveyed, UmlReference source, UmlReference target) =>
        new UmlElement("InformationFlow", id, name).Refer("conveyed", conveyed).Refer("informationSource", source).Refer("informationTarget", target);

    /// <summary>Documents an element with a comment that it owns.</summary>
    public static UmlElement Document(this UmlElement element, string? text) => text == null ? element
        : element.Add("ownedComment", new UmlElement("Comment", $"{element.Id}.doc").Set("body", text).Refer("annotatedElement", new(null, element.Id)));

    /// <summary>Gives a property or a parameter its bounds, when they are not exactly one, which UML assumes.</summary>
    /// <param name="upper">Null for any number.</param>
    public static UmlElement Bounds(this UmlElement element, int lower, int? upper, bool ordered = false, bool unique = true)
    {
        if (lower != 1 || upper != 1)
            element.Add("lowerValue", new UmlElement("LiteralInteger", $"{element.Id}.lower").Set("value", lower.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                .Add("upperValue", new UmlElement("LiteralUnlimitedNatural", $"{element.Id}.upper").Set("value", upper?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "*"));
        return element.Set("isOrdered", ordered ? "true" : null).Set("isUnique", unique ? null : "false");
    }

    /// <summary>The lower and the upper bound of a property or a parameter: one and one when it gives none.</summary>
    public static (int Lower, int? Upper) BoundsOf(UmlElement element)
    {
        var lower = element.Owned("lowerValue").FirstOrDefault()?["value"];
        var upper = element.Owned("upperValue").FirstOrDefault()?["value"];
        return (lower == null ? 1 : int.Parse(lower, System.Globalization.CultureInfo.InvariantCulture),
            upper == null ? 1 : upper == "*" ? null : int.Parse(upper, System.Globalization.CultureInfo.InvariantCulture));
    }
}
