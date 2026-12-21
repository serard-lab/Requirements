using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;

namespace RaC.Modeling.Transformations;

/// <summary>A parameter of an operation that a plan adds to a component.</summary>
/// <param name="Direction">in or return.</param>
/// <param name="Type">As the refinement file points to it: a primitive of UML, or a type of the plan's resource or of a package that it imports.</param>
public sealed record RefinedParameter(string Name, string Direction, UmlReference Type)
{
    /// <summary>The ID that the parameter already has, in a UML file that gave it. RaC derives one from the names when null.</summary>
    public string? Id { get; init; }
}

/// <summary>An operation that a plan adds to one of its components, besides those that the system gives it.</summary>
/// <param name="Component">The ID of the derived component, such as orders.component.part-orders.</param>
/// <param name="Name">The name of the operation in UML, such as cancelOrder.</param>
public sealed record RefinedOperation(string Component, string Name, IReadOnlyList<RefinedParameter> Parameters)
{
    /// <summary>The ID that the operation already has, in a UML file that gave it: the design then has the element that the file has. RaC derives one from the names when null.</summary>
    public string? Id { get; init; }
}

/// <summary>A field of a value that a plan adds.</summary>
/// <param name="Type">As the refinement file points to it: a primitive of UML, a type of the plan's resource or of a package that it imports, or another type of the file.</param>
/// <param name="Upper">Null for any number.</param>
public sealed record RefinedAttribute(string Name, UmlReference Type, int Lower = 1, int? Upper = 1)
{
    /// <summary>The ID that the attribute already has. RaC derives one from the names when null.</summary>
    public string? Id { get; init; }
}

/// <summary>A value or an enumeration that the software of a plan has, and the system does not.</summary>
/// <param name="Name">The name in UML, such as OrderNote.</param>
/// <param name="Literals">The values of an enumeration, in their order. Empty for a value.</param>
public sealed record RefinedType(string Name, bool IsEnumeration, IReadOnlyList<RefinedAttribute> Attributes, IReadOnlyList<string> Literals)
{
    /// <summary>The ID that the type already has. RaC derives one from the names when null.</summary>
    public string? Id { get; init; }
}

/// <summary>
/// The refinements that a plan authors, in models/design/&lt;Name&gt;.design.uml: what its software has besides what the
/// system asks of it. The file is a UML package of its own. A class of it refines a derived component through an
/// Abstraction whose supplier is the component, by ID, and the operations of the class become operations of the
/// component in the effective design. A data type or an enumeration of the file, which refines nothing, is a type of the
/// plan: the effective design has it beside those of the system. A refinement adds: it never changes what the system gave.
/// </summary>
public static class Refinements
{
    /// <summary>The folder of the refinement files, in the folder of the manifest.</summary>
    public const string Folder = "design";

    /// <summary>What the name of a refinement file ends with.</summary>
    public const string Suffix = ".design.uml";

    /// <summary>The file of the refinements of a plan, from its name: Orders.design.uml.</summary>
    public static string FileOf(string plan) => plan + Suffix;

    /// <summary>The effective designs: the derived ones, with the refinements of each plan applied.</summary>
    /// <param name="refinements">The refinement resources, each named after its file, such as Orders.design.uml.</param>
    /// <param name="folder">The folder of the files from the root of the workspace, for the locations of the diagnostics.</param>
    public static DesignSet Apply(DesignSet designs, IReadOnlyList<UmlResource> refinements, string folder)
    {
        if (refinements.Count == 0 || designs.IsBlocked) return designs;
        var diagnostics = new List<ModelDiagnostic>(designs.Diagnostics);
        var correspondences = new List<Correspondence>(designs.Correspondences);
        var resources = designs.Resources.ToList();

        foreach (var refinement in refinements.OrderBy(refinement => refinement.Name, StringComparer.Ordinal))
        {
            var location = $"{folder}/{refinement.Name}(1,1)";
            var plan = designs.Allocation.Plans.FirstOrDefault(plan => FileOf(plan.Plan.Name) == refinement.Name);
            void Error(string code, string message, string? resolution = null, string rule = "refinement-operation") =>
                diagnostics.Add(new(code, DiagnosticSeverity.Error, message) { Location = location, Plans = plan == null ? [] : [plan.Plan.Id], Resolution = resolution, Rule = Rules.Named(rule) });
            if (plan == null)
            {
                Error("orphaned-refinement", $"{refinement.Name} refines no plan of the manifest: its name is not that of a plan, followed by {Suffix}.",
                    $"Rename it after its plan, such as {FileOf(designs.Allocation.Plans.FirstOrDefault()?.Plan.Name ?? "Orders")}, or remove it.");
                continue;
            }
            var unit = plan.Plan.Id;
            var index = resources.FindIndex(resource => resource.Root.Id == unit);
            var derived = resources[index];
            var known = derived.Elements();
            var owned = refinement.Elements();
            var added = new List<(string Component, UmlElement Operation)>();

            // The types of the plan: values and enumerations that the system does not give.
            var types = new List<UmlElement>();
            var given = derived.Root.Owned("packagedElement").Select(element => element.Name).OfType<string>().ToHashSet(StringComparer.Ordinal);
            var candidates = refinement.Root.Owned("packagedElement").Where(element => element.Metaclass is "DataType" or "Enumeration").ToArray();
            var named = candidates.Select(candidate => candidate.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var type in candidates)
            {
                if (type.Name == null || known.ContainsKey(type.Id))
                {
                    Error("refinement-conflict", type.Name == null ? $"{type} of {refinement.Name} has no name." : $"{refinement.Name} has a type with the ID {type.Id}, which another element of {derived.Name} has.",
                        type.Name == null ? "Name it." : "Give it an ID of its own.", "refinement-type");
                    continue;
                }
                if (!given.Add(type.Name))
                {
                    Error("refinement-conflict", $"{refinement.Name} gives {plan.Plan.Name} a type {type.Name}, which {derived.Name} already has. A refinement adds, and never changes a type of the system.",
                        "Give the type of the plan another name, or change the type in the system, which owns it.", "refinement-type");
                    continue;
                }
                // A type of the plan is made of what the designs have, and of the other types of the file.
                var outside = type.Descendants().SelectMany(element => element.References)
                    .Where(reference => reference.Target.Resource == null && reference.Property != "annotatedElement" && !named.Contains(reference.Target.Id)).ToArray();
                if (outside.Length > 0)
                {
                    Error("refinement", $"{type.Name} of {refinement.Name} points to {outside[0].Target.Id}, which is not a type of the file.",
                        $"Type its attributes by a primitive of UML, by a type of {derived.Name}, of a package that the plan imports, or by another data type or enumeration of the file.", "refinement-type");
                    continue;
                }
                types.Add(type);
            }
            var local = types.Select(type => type.Id).ToHashSet(StringComparer.Ordinal);

            foreach (var abstraction in refinement.Root.Owned("packagedElement").Where(element => element.Metaclass == "Abstraction"))
            {
                var supplier = abstraction.Targets("supplier").FirstOrDefault();
                var client = abstraction.Targets("client").FirstOrDefault();
                if (client is not { Resource: null } || !owned.TryGetValue(client.Id, out var refining))
                {
                    Error("refinement", $"The abstraction {abstraction.Id} has no client in {refinement.Name}: the class whose operations refine the component.");
                    continue;
                }
                if (supplier?.Resource != derived.Name || !known.TryGetValue(supplier.Id, out var component) || component.Metaclass != "Component")
                {
                    Error("orphaned-refinement", $"{refining.Name ?? refining.Id} refines {supplier?.ToString() ?? "nothing"}, which is not a component of the design of {plan.Plan.Name}.",
                        "The system no longer gives that component, or its persistent ID changed. Point the abstraction to a component of the plan, or remove the refinement.");
                    continue;
                }
                // What the component already has: its own operations, and those of the interfaces of its ports.
                var inherited = component.Owned("ownedOperation").Concat(derived.Root.Owned("packagedElement").Where(element => element.Metaclass == "Interface").SelectMany(contract => contract.Owned("ownedOperation")))
                    .Select(operation => operation.Name).ToHashSet(StringComparer.Ordinal);
                foreach (var operation in refining.Owned("ownedOperation"))
                {
                    if (inherited.Contains(operation.Name))
                    {
                        Error("refinement-conflict", $"{refinement.Name} gives {component.Name} an operation {operation.Name}, which the system already gives it. A refinement adds, and never changes a contract.",
                            $"Change the action or the port in the system, which owns {operation.Name}, or give the refinement another name.");
                        continue;
                    }
                    if (known.ContainsKey(operation.Id) || added.Any(other => other.Operation.Id == operation.Id))
                    {
                        Error("refinement-conflict", $"{refinement.Name} has an operation with the ID {operation.Id}, which another element of {derived.Name} has.", "Give it an ID of its own.");
                        continue;
                    }
                    var outside = operation.Descendants().SelectMany(element => element.References)
                        .Where(reference => reference.Target.Resource == null && reference.Property != "annotatedElement" && !local.Contains(reference.Target.Id)).ToArray();
                    if (outside.Length > 0)
                    {
                        Error("refinement", $"The operation {operation.Name} of {refinement.Name} is typed by {outside[0].Target.Id}, an element of the refinement file that is not a type of the plan.",
                            $"Type it by a primitive of UML, by a type of {derived.Name}, of a package that the plan imports, or by a data type or an enumeration of the file.");
                        continue;
                    }
                    added.Add((component.Id, operation));
                    inherited.Add(operation.Name);
                }
            }
            foreach (var other in refinement.Root.Owned("packagedElement").Where(element => element.Metaclass is not ("Abstraction" or "Class" or "DataType" or "Enumeration")))
                diagnostics.Add(new("refinement-ignored", DiagnosticSeverity.Information,
                    $"{other} of {refinement.Name} stays in the file: RaC applies the operations of a class that refines a component, and the data types and enumerations of the plan, and nothing else yet.")
                    { Location = location, Plans = [unit] });
            if (added.Count == 0 && types.Count == 0) continue;

            // In the effective design, what pointed to the derived resource points inside it.
            UmlReference Inside(UmlReference reference) => reference.Resource == derived.Name ? new(null, reference.Id) : reference;
            resources[index] = new(derived.Name, Clone(derived.Root, reference => reference, element =>
                added.Where(pair => pair.Component == element.Id).Select(pair => ("ownedOperation", Clone(pair.Operation, Inside, _ => [])))
                    .Concat(element == derived.Root ? types.Select(type => ("packagedElement", Clone(type, Inside, _ => []))) : [])));
            foreach (var type in types)
                correspondences.Add(new(type.Id, "refinement", Outcome.Exact, Rules.Named("refinement-type")) { Unit = unit, Target = $"{derived.Name}#{type.Id}", Location = location });
            foreach (var (_, operation) in added)
                correspondences.Add(new(operation.Id, "refinement", Outcome.Exact, Rules.Named("refinement-operation")) { Unit = unit, Target = $"{derived.Name}#{operation.Id}", Location = location });
        }

        if (!diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && !designs.Diagnostics.Contains(diagnostic)))
            foreach (var problem in UmlFacts.Problems(resources))
                diagnostics.Add(new("uml-invalid", DiagnosticSeverity.Error, problem) { Resolution = "A refinement points to an element that the designs do not have, or repeats a name." });
        return new(designs.Allocation) { Resources = resources, Correspondences = correspondences, Requirements = designs.Requirements, Diagnostics = diagnostics };
    }

    /// <summary>The correspondences of the operations and the types that refinements added, by their target.</summary>
    public static bool IsRefinement(Correspondence correspondence) => correspondence.Role == "refinement";

    /// <summary>
    /// The refinement resource of a plan with one more operation, or with the operation of that name replaced. The other
    /// elements of the resource are kept as they are.
    /// </summary>
    /// <param name="existing">The resource as the file holds it, or null when the plan has no refinement yet.</param>
    /// <param name="plan">The ID and the name of the plan, and the file of its derived design.</param>
    /// <param name="componentName">The name of the derived component, which the refining class takes.</param>
    public static UmlResource With(UmlResource? existing, (string Id, string Name, string Design) plan, string componentName, RefinedOperation operation)
    {
        var root = existing?.Root ?? Uml.Package($"{plan.Id}.design", $"{plan.Name}Design");
        var elements = existing?.Elements() ?? new Dictionary<string, UmlElement>();
        // The class that already refines the component, or a new one.
        var refining = root.Owned("packagedElement").Where(element => element.Metaclass == "Abstraction" && element.Targets("supplier").Any(supplier => supplier.Resource == plan.Design && supplier.Id == operation.Component))
            .Select(abstraction => abstraction.Targets("client").FirstOrDefault()).Where(client => client is { Resource: null } && elements.ContainsKey(client.Id)).Select(client => elements[client!.Id]).FirstOrDefault();
        var classId = refining?.Id ?? Free(elements, $"{plan.Id}.design.{Slug(operation.Component[(operation.Component.LastIndexOf('.') + 1)..])}");
        var operationId = operation.Id ?? refining?.Owned("ownedOperation").FirstOrDefault(known => known.Name == operation.Name)?.Id ?? Free(elements, $"{classId}.{Slug(operation.Name)}");

        var made = Uml.Operation(operationId, operation.Name);
        foreach (var parameter in operation.Parameters)
            made.Add("ownedParameter", Uml.Parameter(parameter.Id ?? $"{operationId}.{(parameter.Direction == "return" ? "return" : Slug(parameter.Name))}", parameter.Name, parameter.Direction, parameter.Type));

        if (refining == null)
        {
            var copy = Clone(root, reference => reference, _ => []);
            copy.Add("packagedElement", new UmlElement("Class", classId, componentName).Add("ownedOperation", made));
            copy.Add("packagedElement", new UmlElement("Abstraction", $"{classId}.refines", "refine").Refer("client", new(null, classId)).Refer("supplier", new(plan.Design, operation.Component)));
            return new(FileOf(plan.Name), copy);
        }
        // The operation of that name, or of that ID, gives way to the new one.
        var replaced = refining.Owned("ownedOperation").Where(known => known.Name == operation.Name || known.Id == operationId).Select(known => known.Id).ToHashSet(StringComparer.Ordinal);
        return new(FileOf(plan.Name), Clone(root, reference => reference, element => element.Id == classId ? [("ownedOperation", made)] : [], element => !replaced.Contains(element.Id)));
    }

    /// <summary>
    /// The refinement resource of a plan with one more type, or with the type of that name replaced. The type, its
    /// attributes and its literals keep the IDs that they have; what is new gets an ID from the names.
    /// </summary>
    public static UmlResource With(UmlResource? existing, (string Id, string Name) plan, RefinedType type)
    {
        var root = existing?.Root ?? Uml.Package($"{plan.Id}.design", $"{plan.Name}Design");
        var elements = existing?.Elements() ?? new Dictionary<string, UmlElement>();
        var known = root.Owned("packagedElement").FirstOrDefault(element => element.Metaclass is "DataType" or "Enumeration" && (element.Name == type.Name || element.Id == type.Id));
        var id = type.Id ?? known?.Id ?? Free(elements, $"{plan.Id}.design.{Slug(type.Name)}");
        // A member of the type it replaces keeps its ID; another element of the file keeps its own.
        string Member(string name, string? given)
        {
            if (given != null) return given;
            if (known?.Children.FirstOrDefault(child => child.Name == name && child.Role is "ownedAttribute" or "ownedLiteral") is { } same) return same.Id;
            var taken = elements.Where(element => known == null || !known.Descendants().Contains(element.Value)).ToDictionary(element => element.Key, element => element.Value);
            return Free(taken, $"{id}.{Slug(name)}");
        }

        var made = type.IsEnumeration ? Uml.Enumeration(id, type.Name) : Uml.DataType(id, type.Name);
        foreach (var literal in type.Literals) made.Add("ownedLiteral", Uml.Literal(Member(literal, null), literal));
        foreach (var attribute in type.Attributes)
        {
            var property = Uml.Property(Member(attribute.Name, attribute.Id), attribute.Name, attribute.Type);
            made.Add("ownedAttribute", property.Bounds(attribute.Lower, attribute.Upper));
        }
        return new(FileOf(plan.Name), Clone(root, reference => reference, element => element == root ? [("packagedElement", made)] : [], element => element != known));
    }

    private static string Free(IReadOnlyDictionary<string, UmlElement> elements, string id)
    {
        var free = id;
        for (var number = 2; elements.ContainsKey(free); number++) free = $"{id}-{number}";
        return free;
    }

    /// <summary>A name as a part of an ID: its words in lower case, with - between them.</summary>
    public static string Slug(string name)
    {
        var slug = new System.Text.StringBuilder();
        foreach (var letter in name)
        {
            if (char.IsAsciiLetterUpper(letter) && slug.Length > 0 && slug[^1] != '-') slug.Append('-');
            slug.Append(char.IsAsciiLetterOrDigit(letter) ? char.ToLowerInvariant(letter) : '-');
        }
        return slug.Length == 0 || !char.IsAsciiLetter(slug[0]) ? $"x{slug}" : slug.ToString();
    }

    // A copy of an element and of what it owns. A design is never changed in place: another one is made.
    private static UmlElement Clone(UmlElement element, Func<UmlReference, UmlReference> refer, Func<UmlElement, IEnumerable<(string Role, UmlElement Child)>> more, Func<UmlElement, bool>? keep = null)
    {
        var copy = new UmlElement(element.Metaclass, element.Id, element.Name);
        foreach (var (property, value) in element.Values) copy.Set(property, value);
        foreach (var (property, target) in element.References) copy.Refer(property, refer(target));
        foreach (var child in element.Children.Where(child => keep?.Invoke(child) != false)) copy.Add(child.Role!, Clone(child, refer, more, keep));
        foreach (var (role, child) in more(element)) copy.Add(role, child);
        return copy;
    }
}
