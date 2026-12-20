namespace RaC.Interchange.Uml;

public enum UmlChangeKind { Added, Removed, Changed }

/// <summary>One difference between two models: an element that only one has, or a field of an element that both have.</summary>
/// <param name="Element">The resource and the ID, such as Contracts.uml#contracts.property.request-payment-attempt.</param>
/// <param name="Name">The name of the element, after the change when it is the name that changed.</param>
/// <param name="Field">The field that changed, such as name or type. Null for an element that was added or removed.</param>
public sealed record UmlChange(UmlChangeKind Kind, string Element, string Metaclass, string? Name, string? Field = null, string? Before = null, string? After = null)
{
    public override string ToString() => Kind switch
    {
        UmlChangeKind.Changed => $"changed {Metaclass} {Element}: {Field} {Before ?? "(none)"} -> {After ?? "(none)"}",
        _ => $"{Kind.ToString().ToLowerInvariant()} {Metaclass} {Element}{(Name == null ? "" : $" {Name}")}"
    };
}

/// <summary>
/// The facts of a set of UML resources, element by element: what two models, or two readers of one model, must agree
/// on. An element is known by its resource and its ID, never by its name or its place.
/// </summary>
public static class UmlFacts
{
    /// <summary>The field that holds the metaclass, the owner's ID and the property of the owner. The others are named after the properties of UML.</summary>
    public const string Metaclass = "@metaclass", Owner = "@owner", Role = "@role";

    /// <summary>
    /// The fields of each element, by resource and ID. A field holds the value of a property, or what the property points
    /// to, with a space between several targets, in the order of the model.
    /// </summary>
    /// <exception cref="InvalidDataException">Two elements of a resource have the same ID.</exception>
    public static SortedDictionary<string, SortedDictionary<string, string>> Of(IEnumerable<UmlResource> resources)
    {
        var facts = new SortedDictionary<string, SortedDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var resource in resources)
            foreach (var element in resource.Elements().Values)
            {
                var fields = new SortedDictionary<string, string>(element.Values, StringComparer.Ordinal) { [Metaclass] = element.Metaclass };
                if (element.Owner != null) (fields[Owner], fields[Role]) = (element.Owner.Id, element.Role!);
                foreach (var same in element.References.GroupBy(reference => reference.Property))
                    fields[same.Key] = string.Join(' ', same.Select(reference => reference.Target.Resource == null ? $"{resource.Name}#{reference.Target.Id}" : reference.Target.ToString()));
                facts[$"{resource.Name}#{element.Id}"] = fields;
            }
        return facts;
    }

    /// <summary>The facts as lines, one per field, in an order that depends on nothing but the facts.</summary>
    public static IReadOnlyList<string> Lines(SortedDictionary<string, SortedDictionary<string, string>> facts) =>
        [.. facts.SelectMany(element => element.Value.Select(field => $"{element.Key} {field.Key}={field.Value}"))];

    /// <summary>What changed from one model to another, in the order of the elements, then of the fields.</summary>
    public static IReadOnlyList<UmlChange> Compare(SortedDictionary<string, SortedDictionary<string, string>> before, SortedDictionary<string, SortedDictionary<string, string>> after)
    {
        var changes = new List<UmlChange>();
        foreach (var key in before.Keys.Union(after.Keys).Order(StringComparer.Ordinal))
        {
            var (had, has) = (before.GetValueOrDefault(key), after.GetValueOrDefault(key));
            if (had == null) changes.Add(new(UmlChangeKind.Added, key, has![Metaclass], has.GetValueOrDefault("name")));
            else if (has == null) changes.Add(new(UmlChangeKind.Removed, key, had[Metaclass], had.GetValueOrDefault("name")));
            else
                foreach (var field in had.Keys.Union(has.Keys).Order(StringComparer.Ordinal))
                    if (had.GetValueOrDefault(field) != has.GetValueOrDefault(field))
                        changes.Add(new(UmlChangeKind.Changed, key, has[Metaclass], has.GetValueOrDefault("name"), field, had.GetValueOrDefault(field), has.GetValueOrDefault(field)));
        }
        return changes;
    }

    /// <summary>
    /// What is wrong in a set of resources that must stand alone: an ID that cannot be written, a pointer to nothing, a
    /// pointer out of the set, or two members that one name cannot tell apart. Empty when the set is sound.
    /// </summary>
    public static IReadOnlyList<string> Problems(IReadOnlyList<UmlResource> resources)
    {
        var problems = new List<string>();
        var ids = new Dictionary<string, IReadOnlyDictionary<string, UmlElement>>(StringComparer.Ordinal);
        foreach (var resource in resources)
        {
            try
            {
                if (!ids.TryAdd(resource.Name, resource.Elements())) problems.Add($"Two resources are named {resource.Name}.");
            }
            catch (InvalidDataException error)
            {
                problems.Add(error.Message);
            }
        }
        string[] primitives = ["Boolean", "Integer", "Real", "String", "UnlimitedNatural"];
        foreach (var resource in resources)
            foreach (var element in resource.Root.Descendants())
            {
                foreach (var (property, target) in element.References)
                {
                    if (target.Resource == Uml.PrimitiveTypes)
                    {
                        if (!primitives.Contains(target.Id)) problems.Add($"{resource.Name}#{element.Id}: {property} points to {target.Id}, which is not a primitive type of UML.");
                    }
                    else if (!ids.TryGetValue(target.Resource ?? resource.Name, out var known))
                        problems.Add($"{resource.Name}#{element.Id}: {property} points to {target}, in a resource that is not part of the set.");
                    else if (!known.ContainsKey(target.Id))
                        problems.Add($"{resource.Name}#{element.Id}: {property} points to {target}, which does not exist.");
                }
                foreach (var role in new[] { "ownedAttribute", "ownedLiteral", "ownedParameter", "packagedElement" })
                    foreach (var same in element.Owned(role).Where(child => child.Name != null).GroupBy(child => (child.Name, Kind: role == "packagedElement" ? child.Metaclass : "")).Where(same => same.Count() > 1))
                        problems.Add($"{resource.Name}#{element.Id}: {same.Count()} members are named {same.Key.Name}: {string.Join(", ", same.Select(child => child.Id))}.");
            }
        return problems;
    }
}
