using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;

namespace RaC.Modeling.Transformations;

/// <summary>A change of a design, with who owns what changed and who else uses it.</summary>
/// <param name="Unit">The ID of the plan or of the shared package whose resource holds the element.</param>
/// <param name="Consumers">The IDs of the other plans and packages that point to the element, or to the type that holds it.</param>
public sealed record ImpactedChange(UmlChange Change, string Unit, IReadOnlyList<string> Consumers);

/// <summary>Finds who a change concerns. The selection of a plan never limits it: a change of a shared type names every consumer.</summary>
public static class ChangeImpact
{
    /// <param name="before">The facts that were accepted, as <see cref="UmlFacts.Of"/> gives them.</param>
    /// <param name="after">The facts that are proposed.</param>
    public static IReadOnlyList<ImpactedChange> Of(SortedDictionary<string, SortedDictionary<string, string>> before, SortedDictionary<string, SortedDictionary<string, string>> after)
    {
        var changes = UmlFacts.Compare(before, after);
        var impacted = new List<ImpactedChange>();
        foreach (var change in changes)
        {
            var resource = Resource(change.Element);
            // An element that was removed is only in the facts of before, and its consumers may be on either side.
            var group = new HashSet<string>(StringComparer.Ordinal);
            var consumers = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var facts in new[] { before, after })
            {
                if (!facts.ContainsKey(change.Element)) continue;
                var top = Top(facts, change.Element);
                foreach (var key in facts.Keys.Where(key => Resource(key) == resource && (key == top || Top(facts, key) == top))) group.Add(key);
            }
            foreach (var facts in new[] { before, after })
                foreach (var (key, fields) in facts)
                    if (Resource(key) != resource && fields.Any(field => field.Key[0] != '@' && field.Value.Split(' ').Any(group.Contains)) && Unit(facts, Resource(key)) is { } consumer)
                        consumers.Add(consumer);
            impacted.Add(new(change, Unit(after, resource) ?? Unit(before, resource) ?? resource, [.. consumers]));
        }
        return impacted;
    }

    private static string Resource(string key) => key[..key.LastIndexOf('#')];

    // The member of the root package that holds an element, or the element when it is one, or the root.
    private static string Top(SortedDictionary<string, SortedDictionary<string, string>> facts, string key)
    {
        var resource = Resource(key);
        while (facts[key].TryGetValue(UmlFacts.Owner, out var owner) && facts.TryGetValue($"{resource}#{owner}", out var fields) && fields.ContainsKey(UmlFacts.Owner)) key = $"{resource}#{owner}";
        return key;
    }

    // The ID of the root package of a resource, which is the ID of its plan or of its shared package.
    private static string? Unit(SortedDictionary<string, SortedDictionary<string, string>> facts, string resource) =>
        facts.FirstOrDefault(element => Resource(element.Key) == resource && !element.Value.ContainsKey(UmlFacts.Owner)).Key is { } root ? root[(root.LastIndexOf('#') + 1)..] : null;
}

/// <summary>
/// Views of the designs, as Mermaid text. A view shows elements of the UML resources and owns none: making another
/// view never makes another program.
/// </summary>
public static class DesignViews
{
    /// <summary>The components of every plan, what is outside, and the messages between them.</summary>
    public static string Components(IReadOnlyList<UmlResource> resources)
    {
        var text = new StringBuilder("flowchart LR\n");
        var plans = resources.Where(resource => resource.Root.Metaclass == "Model").ToArray();
        // A part of the system is known by the last part of the derived IDs: the same in the model that owns it and in the context of its peers.
        var owned = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var plan in plans)
        {
            text.Append($"    subgraph {Node(plan.Root.Id)}[\"{plan.Root.Name}\"]\n");
            foreach (var component in plan.Root.Owned("packagedElement").Where(element => element.Metaclass == "Component"))
            {
                owned[Part(plan.Root.Id, "component", component.Id)] = Node(component.Id);
                text.Append($"        {Node(component.Id)}[\"{component.Name}\"]\n");
            }
            text.Append("    end\n");
        }
        var outside = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var edges = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var plan in plans)
        {
            var elements = plan.Elements();
            string End(UmlReference reference)
            {
                var element = elements[reference.Id];
                if (element.Metaclass == "Port") return Node(element.Owner!.Id);
                var part = Part(plan.Root.Id, "context", element.Id);
                if (owned.TryGetValue(part, out var node)) return node;
                outside[part] = element.Metaclass == "Actor" ? $"([\"{element.Name}\"])" : $"[\"{element.Name}\"]";
                return Node($"outside.{part}");
            }
            foreach (var flow in plan.Root.Owned("packagedElement").Where(element => element.Metaclass == "InformationFlow"))
            {
                var conveyed = string.Join(", ", flow.Targets("conveyed").Select(type => Name(resources, plan, type)));
                edges[Part(plan.Root.Id, "flow", flow.Id)] = $"    {End(flow.Targets("informationSource").First())} -->|\"{flow.Name}: {conveyed}\"| {End(flow.Targets("informationTarget").First())}\n";
            }
        }
        foreach (var (part, shape) in outside) text.Append($"    {Node($"outside.{part}")}{shape}\n");
        foreach (var edge in edges.Values) text.Append(edge);
        return text.ToString();
    }

    /// <summary>The types, the interfaces and the components of one resource, with their members.</summary>
    /// <param name="resources">Every resource of the set, where the names of imported types are found.</param>
    public static string Classes(IReadOnlyList<UmlResource> resources, UmlResource resource)
    {
        var text = new StringBuilder("classDiagram\n");
        var links = new List<string>();
        var elements = resource.Elements();
        string Signature(UmlElement operation)
        {
            var parameters = operation.Owned("ownedParameter").ToArray();
            var returned = parameters.FirstOrDefault(parameter => parameter["direction"] == "return");
            return $"+{operation.Name}({string.Join(", ", parameters.Where(parameter => parameter != returned).Select(parameter => $"{Typed(parameter)} {parameter.Name}"))}){(returned == null ? "" : $" {Typed(returned)}")}";
        }
        string Typed(UmlElement element)
        {
            var (lower, upper) = Uml.BoundsOf(element);
            var name = element.Targets("type").Select(type => Name(resources, resource, type)).FirstOrDefault() ?? "?";
            return (lower, upper) switch { (1, 1) => name, (0, 1) => $"{name}?", _ => $"{name}[{lower}..{upper?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "*"}]" };
        }
        foreach (var element in resource.Root.Owned("packagedElement"))
        {
            var kind = element.Metaclass switch { "DataType" => "dataType", "Enumeration" => "enumeration", "Interface" => "interface", "Component" => "component", _ => null };
            if (kind == null) continue;
            text.Append($"    class {element.Name} {{\n        <<{kind}>>\n");
            foreach (var literal in element.Owned("ownedLiteral")) text.Append($"        {literal.Name}\n");
            foreach (var attribute in element.Owned("ownedAttribute").Where(attribute => attribute.Metaclass == "Property")) text.Append($"        +{Typed(attribute)} {attribute.Name}\n");
            foreach (var operation in element.Owned("ownedOperation")) text.Append($"        {Signature(operation)}\n");
            text.Append("    }\n");
            foreach (var general in element.Owned("generalization").SelectMany(generalization => generalization.Targets("general")))
                links.Add($"    {Name(resources, resource, general)} <|-- {element.Name}\n");
            foreach (var port in element.Owned("ownedAttribute").Where(attribute => attribute.Metaclass == "Port"))
            {
                // A port provides its type and requires what that type uses, or the reverse when it is conjugated.
                var type = elements[port.Targets("type").First().Id];
                var used = resource.Root.Owned("packagedElement").Where(usage => usage.Metaclass == "Usage" && usage.Targets("client").Any(client => client.Id == type.Id))
                    .SelectMany(usage => usage.Targets("supplier")).Select(supplier => elements[supplier.Id]);
                var conjugated = port["isConjugated"] == "true";
                links.Add($"    {type.Name} {(conjugated ? "<.." : "<|..")} {element.Name} : {port.Name}\n");
                foreach (var other in used) links.Add($"    {other.Name} {(conjugated ? "<|.." : "<..")} {element.Name} : {port.Name}\n");
            }
        }
        foreach (var link in links) text.Append(link);
        return text.ToString();
    }

    /// <summary>
    /// The behavior of one resource: a state diagram for each state machine, named Plan.Machine.states, with what each state
    /// performs, a sequence diagram for each interaction, named Plan.scenario.sequence, and a flowchart for each activity,
    /// named Plan.Activity.activity.
    /// </summary>
    public static IEnumerable<(string Name, string Text)> Behaviors(IReadOnlyList<UmlResource> resources, UmlResource resource)
    {
        var elements = resource.Elements();
        var stem = Path.GetFileNameWithoutExtension(resource.Name);
        foreach (var machine in elements.Values.Where(element => element.Metaclass == "StateMachine"))
        {
            var text = new StringBuilder("stateDiagram-v2\n");
            foreach (var region in machine.Owned("region"))
            {
                foreach (var state in region.Owned("subvertex").Where(vertex => vertex.Metaclass == "State"))
                {
                    text.Append($"    state \"{state.Name}\" as {Node(state.Id)}\n");
                    foreach (var line in Performed(state)) text.Append($"    {Node(state.Id)} : {line}\n");
                }
                foreach (var transition in region.Owned("transition"))
                {
                    string End(string property) => transition.Targets(property).First().Id is var id && elements[id].Metaclass == "Pseudostate" ? "[*]" : Node(id);
                    var trigger = transition.Owned("trigger").FirstOrDefault()?.Name;
                    var guard = transition.Owned("guard").SelectMany(constraint => constraint.Owned("specification")).FirstOrDefault()?["body"];
                    var label = string.Join(" ", new[] { transition.Name ?? trigger, guard == null ? null : $"[{guard}]" }.OfType<string>());
                    text.Append($"    {End("source")} --> {End("target")}{(label.Length == 0 ? "" : $" : {label}")}\n");
                }
            }
            yield return ($"{stem}.{machine.Name}.states", text.ToString());
        }
        foreach (var interaction in resource.Root.Owned("packagedElement").Where(element => element.Metaclass == "Interaction"))
        {
            var text = new StringBuilder("sequenceDiagram\n");
            foreach (var lifeline in interaction.Owned("lifeline")) text.Append($"    participant {Node(lifeline.Id)} as {lifeline.Name}\n");
            string Covered(UmlElement message, string end) => Node(elements[message.Targets(end).First().Id].Targets("covered").First().Id);
            foreach (var message in interaction.Owned("message"))
            {
                // What the message carries: the type of the parameter of the operation that it calls.
                var carried = message.Targets("signature").Select(signature => elements[signature.Id].Owned("ownedParameter").FirstOrDefault(parameter => parameter["direction"] == "in"))
                    .OfType<UmlElement>().SelectMany(parameter => parameter.Targets("type")).Select(type => Name(resources, resource, type)).FirstOrDefault();
                text.Append($"    {Covered(message, "sendEvent")}-){Covered(message, "receiveEvent")}: {message.Name}{(carried == null ? "" : $" ({carried})")}\n");
            }
            yield return ($"{stem}.{interaction.Name}.sequence", text.ToString());
        }
        foreach (var activity in resource.Root.Owned("packagedElement").Where(element => element.Metaclass == "Activity"))
        {
            var text = new StringBuilder("flowchart TD\n");
            foreach (var node in activity.Owned("node"))
                text.Append($"    {Node(node.Id)}{node.Metaclass switch { "InitialNode" => "((\"start\"))", "ActivityFinalNode" => "((\"end\"))", _ => $"[\"{node.Name}\"]" }}\n");
            foreach (var flow in activity.Owned("edge")) text.Append($"    {Node(flow.Targets("source").First().Id)} --> {Node(flow.Targets("target").First().Id)}\n");
            yield return ($"{stem}.{activity.Name}.activity", text.ToString());
        }
    }

    // What a state performs, as its view writes it: entry / notify, do / charge, exit / release.
    private static IEnumerable<string> Performed(UmlElement state) =>
        new[] { ("entry", "entry"), ("doActivity", "do"), ("exit", "exit") }
            .SelectMany(kind => state.Owned(kind.Item1).Select(behavior => $"{kind.Item2} / {behavior.Name}"));

    /// <summary>
    /// The views that are boxes and edges, by the name of their file without .mmd, as a diagram that lays them out itself
    /// draws them: the components, the classes of each resource, each state machine and each activity. A sequence has none. Each box
    /// and edge is the one of the Mermaid view of the same name, with the ID of its element.
    /// </summary>
    public static IEnumerable<(string Name, ViewGraph Graph)> Graphs(IReadOnlyList<UmlResource> resources)
    {
        yield return ("components", ComponentsGraph(resources));
        foreach (var resource in resources)
        {
            var stem = Path.GetFileNameWithoutExtension(resource.Name);
            yield return ($"{stem}.classes", ClassesGraph(resources, resource));
            foreach (var (machine, graph) in StatesGraphs(resource)) yield return ($"{stem}.{machine}.states", graph);
            foreach (var activity in resource.Root.Owned("packagedElement").Where(element => element.Metaclass == "Activity"))
            {
                var nodes = activity.Owned("node").Select(node => new ViewNode(node.Id, node.Metaclass switch { "InitialNode" => "initial", "ActivityFinalNode" => "final", _ => "action" },
                    node.Metaclass is "InitialNode" or "ActivityFinalNode" ? "" : node.Name ?? node.Id, [])).ToArray();
                var edges = activity.Owned("edge").Select(flow => new ViewEdge(flow.Id, flow.Targets("source").First().Id, flow.Targets("target").First().Id, "flow", null)).ToArray();
                yield return ($"{stem}.{activity.Name}.activity", new(nodes, edges));
            }
        }
    }

    private static ViewGraph ComponentsGraph(IReadOnlyList<UmlResource> resources)
    {
        var nodes = new List<ViewNode>();
        var plans = resources.Where(resource => resource.Root.Metaclass == "Model").ToArray();
        var owned = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var plan in plans)
        {
            nodes.Add(new(plan.Root.Id, "plan", plan.Root.Name ?? plan.Root.Id, []));
            foreach (var component in plan.Root.Owned("packagedElement").Where(element => element.Metaclass == "Component"))
            {
                owned[Part(plan.Root.Id, "component", component.Id)] = component.Id;
                nodes.Add(new(component.Id, "component", component.Name ?? component.Id, [], plan.Root.Id));
            }
        }
        var outside = new SortedDictionary<string, ViewNode>(StringComparer.Ordinal);
        var flows = new SortedDictionary<string, ViewEdge>(StringComparer.Ordinal);
        foreach (var plan in plans)
        {
            var elements = plan.Elements();
            string End(UmlReference reference)
            {
                var element = elements[reference.Id];
                if (element.Metaclass == "Port") return element.Owner!.Id;
                var part = Part(plan.Root.Id, "context", element.Id);
                if (owned.TryGetValue(part, out var node)) return node;
                outside[part] = new($"outside.{part}", element.Metaclass == "Actor" ? "actor" : "outside", element.Name ?? part, []);
                return $"outside.{part}";
            }
            foreach (var flow in plan.Root.Owned("packagedElement").Where(element => element.Metaclass == "InformationFlow"))
            {
                var conveyed = string.Join(", ", flow.Targets("conveyed").Select(type => Name(resources, plan, type)));
                flows[Part(plan.Root.Id, "flow", flow.Id)] = new(flow.Id, End(flow.Targets("informationSource").First()), End(flow.Targets("informationTarget").First()), "flow", $"{flow.Name}: {conveyed}");
            }
        }
        return new([.. nodes, .. outside.Values], [.. flows.Values]);
    }

    private static ViewGraph ClassesGraph(IReadOnlyList<UmlResource> resources, UmlResource resource)
    {
        var nodes = new List<ViewNode>();
        var edges = new List<ViewEdge>();
        var elements = resource.Elements();
        string Typed(UmlElement element)
        {
            var (lower, upper) = Uml.BoundsOf(element);
            var name = element.Targets("type").Select(type => Name(resources, resource, type)).FirstOrDefault() ?? "?";
            return (lower, upper) switch { (1, 1) => name, (0, 1) => $"{name}?", _ => $"{name}[{lower}..{upper?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "*"}]" };
        }
        // A type of another resource that a box points to is drawn too, as Mermaid draws a class that it only names.
        var named = new SortedDictionary<string, ViewNode>(StringComparer.Ordinal);
        string Other(UmlReference reference)
        {
            if (reference.Resource == null || reference.Resource == resource.Name) return reference.Id;
            var id = $"{reference.Resource}#{reference.Id}";
            named.TryAdd(id, new(id, "imported", Name(resources, resource, reference), []));
            return id;
        }
        foreach (var element in resource.Root.Owned("packagedElement"))
        {
            var kind = element.Metaclass switch { "DataType" => "dataType", "Enumeration" => "enumeration", "Interface" => "interface", "Component" => "component", _ => null };
            if (kind == null) continue;
            var rows = new List<string>();
            rows.AddRange(element.Owned("ownedLiteral").Select(literal => literal.Name ?? literal.Id));
            rows.AddRange(element.Owned("ownedAttribute").Where(attribute => attribute.Metaclass == "Property").Select(attribute => $"{attribute.Name} : {Typed(attribute)}"));
            foreach (var operation in element.Owned("ownedOperation"))
            {
                var parameters = operation.Owned("ownedParameter").ToArray();
                var returned = parameters.FirstOrDefault(parameter => parameter["direction"] == "return");
                rows.Add($"{operation.Name}({string.Join(", ", parameters.Where(parameter => parameter != returned).Select(parameter => $"{parameter.Name} : {Typed(parameter)}"))}){(returned == null ? "" : $" : {Typed(returned)}")}");
            }
            nodes.Add(new(element.Id, kind, element.Name ?? element.Id, rows));
            foreach (var general in element.Owned("generalization").SelectMany(generalization => generalization.Targets("general")))
                edges.Add(new($"{element.Id}.generalization.{general.Id}", element.Id, Other(general), "generalization", null));
            foreach (var port in element.Owned("ownedAttribute").Where(attribute => attribute.Metaclass == "Port"))
            {
                var type = elements[port.Targets("type").First().Id];
                var used = resource.Root.Owned("packagedElement").Where(usage => usage.Metaclass == "Usage" && usage.Targets("client").Any(client => client.Id == type.Id))
                    .SelectMany(usage => usage.Targets("supplier")).Select(supplier => elements[supplier.Id]);
                var conjugated = port["isConjugated"] == "true";
                edges.Add(new(port.Id, element.Id, type.Id, conjugated ? "requires" : "provides", port.Name));
                foreach (var other in used) edges.Add(new($"{port.Id}.{other.Id}", element.Id, other.Id, conjugated ? "provides" : "requires", port.Name));
            }
        }
        return new([.. nodes, .. named.Values], edges);
    }

    private static IEnumerable<(string Machine, ViewGraph Graph)> StatesGraphs(UmlResource resource)
    {
        var elements = resource.Elements();
        foreach (var machine in elements.Values.Where(element => element.Metaclass == "StateMachine"))
        {
            var nodes = new List<ViewNode>();
            var edges = new List<ViewEdge>();
            foreach (var region in machine.Owned("region"))
            {
                foreach (var state in region.Owned("subvertex").Where(vertex => vertex.Metaclass == "State")) nodes.Add(new(state.Id, "state", state.Name ?? state.Id, [.. Performed(state)]));
                // Mermaid draws every pseudostate as [*]: here the one that transitions leave is the start, and one that they reach is the end.
                foreach (var transition in region.Owned("transition"))
                {
                    string End(string property, string kind)
                    {
                        var id = transition.Targets(property).First().Id;
                        if (elements[id].Metaclass != "Pseudostate") return id;
                        var node = $"{id}.{kind}";
                        if (nodes.All(each => each.Id != node)) nodes.Add(new(node, kind, "", []));
                        return node;
                    }
                    var trigger = transition.Owned("trigger").FirstOrDefault()?.Name;
                    var guard = transition.Owned("guard").SelectMany(constraint => constraint.Owned("specification")).FirstOrDefault()?["body"];
                    var label = string.Join(" ", new[] { transition.Name ?? trigger, guard == null ? null : $"[{guard}]" }.OfType<string>());
                    edges.Add(new(transition.Id, End("source", "initial"), End("target", "final"), "transition", label.Length == 0 ? null : label));
                }
            }
            yield return (machine.Name ?? machine.Id, new(nodes, edges));
        }
    }

    // The name of what a reference points to: a primitive of UML, or an element of the set.
    private static string Name(IReadOnlyList<UmlResource> resources, UmlResource from, UmlReference reference) =>
        reference.Resource == Uml.PrimitiveTypes ? reference.Id
        : resources.FirstOrDefault(resource => resource.Name == (reference.Resource ?? from.Name))?.Elements().GetValueOrDefault(reference.Id)?.Name ?? reference.Id;

    // The part of a derived ID after the unit and the role, such as part-orders in orders.component.part-orders.
    private static string Part(string unit, string role, string id) => id[$"{unit}.{role}.".Length..];

    private static string Node(string id) => string.Concat(id.Select(letter => char.IsAsciiLetterOrDigit(letter) ? letter : '_'));
}

/// <summary>A view as boxes and edges, for a diagram that lays them out itself.</summary>
public sealed record ViewGraph(IReadOnlyList<ViewNode> Nodes, IReadOnlyList<ViewEdge> Edges);

/// <summary>A box of a view: an element with its ID, what it is, its name and the rows under it.</summary>
/// <param name="Kind">plan, component, actor, outside, dataType, enumeration, interface, imported, state, action, initial or final.</param>
/// <param name="Parent">The ID of the box that holds it, such as the plan of a component, or null.</param>
public sealed record ViewNode(string Id, string Kind, string Name, IReadOnlyList<string> Rows, string? Parent = null);

/// <summary>An edge of a view between two boxes, by their IDs.</summary>
/// <param name="Kind">flow (of the components, or of the control of an activity), generalization, provides, requires or transition.</param>
public sealed record ViewEdge(string Id, string Source, string Target, string Kind, string? Label);

/// <summary>What a derivation did, for a person and for a program: the units, the trace of every requirement, every correspondence and every diagnostic.</summary>
public static class TraceReport
{
    /// <summary>The report as JSON, with LF line ends. The same designs give the same bytes.</summary>
    public static string Json(DesignSet set)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new() { Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteNumber("schema", 1);
            json.WriteString("rules", Rules.Version);
            json.WriteString("sysmlReader", SysmlReader.Version);
            json.WriteString("xmiWriter", Xmi.Version);
            json.WriteBoolean("blocked", set.IsBlocked);
            json.WriteStartArray("units");
            foreach (var unit in set.Allocation.BuildOrder)
            {
                var plan = set.Allocation.Plans.FirstOrDefault(plan => plan.Plan.Id == unit);
                var package = set.Allocation.Packages.FirstOrDefault(package => package.Package.Id == unit);
                json.WriteStartObject();
                json.WriteString("id", unit);
                json.WriteString("kind", plan == null ? "package" : "plan");
                json.WriteString("name", plan?.Plan.Name ?? package!.Package.Name);
                json.WriteString("resource", DesignSet.FileOf(plan?.Plan.Name ?? package!.Package.Name));
                Strings(json, "imports", (plan?.Imports ?? package!.Imports).Select(import => import.Package.Id));
                if (plan != null)
                {
                    Strings(json, "usages", plan.Usages.Select(usage => usage.Identity));
                    Strings(json, "targets", plan.Plan.Targets);
                }
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteStartArray("requirements");
            foreach (var requirement in set.Requirements)
            {
                json.WriteStartObject();
                json.WriteString("id", requirement.Id);
                Optional(json, "shortName", requirement.ShortName);
                Optional(json, "name", requirement.Name);
                Optional(json, "text", requirement.Text);
                Optional(json, "subject", requirement.Subject);
                json.WriteString("location", requirement.Location);
                json.WriteStartArray("realizations");
                foreach (var realization in requirement.Realizations)
                {
                    json.WriteStartObject();
                    json.WriteString("action", realization.Action);
                    json.WriteString("usage", realization.Usage);
                    json.WriteString("plan", realization.Plan);
                    json.WriteString("target", realization.Target);
                    Optional(json, "operation", realization.Operation);
                    json.WriteEndObject();
                }
                json.WriteEndArray();
                Strings(json, "unrealized", requirement.Unrealized);
                json.WriteStartArray("verifications");
                foreach (var verification in requirement.Verifications)
                {
                    json.WriteStartObject();
                    json.WriteString("id", verification.Id);
                    Optional(json, "name", verification.Name);
                    Optional(json, "text", verification.Text);
                    json.WriteString("verdict", "pending");
                    json.WriteString("location", verification.Location);
                    if (verification.Scenario.Count > 0)
                    {
                        json.WriteStartArray("scenario");
                        foreach (var message in verification.Scenario)
                        {
                            json.WriteStartObject();
                            json.WriteString("id", message.Id);
                            Optional(json, "name", message.Name);
                            Optional(json, "payload", message.Payload);
                            Optional(json, "from", message.From);
                            Optional(json, "to", message.To);
                            json.WriteEndObject();
                        }
                        json.WriteEndArray();
                        Strings(json, "interactions", verification.Interactions);
                    }
                    json.WriteEndObject();
                }
                json.WriteEndArray();
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteStartArray("correspondences");
            foreach (var correspondence in set.Correspondences)
            {
                json.WriteStartObject();
                json.WriteString("source", correspondence.Source);
                if (correspondence.Path.Count > 0) Strings(json, "path", correspondence.Path);
                json.WriteString("role", correspondence.Role);
                json.WriteString("outcome", Shown(correspondence.Outcome));
                json.WriteString("rule", correspondence.Rule);
                Optional(json, "unit", correspondence.Unit);
                Optional(json, "target", correspondence.Target);
                Optional(json, "binding", correspondence.Binding);
                Optional(json, "location", correspondence.Location);
                Optional(json, "note", correspondence.Note);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteStartArray("diagnostics");
            foreach (var diagnostic in set.Diagnostics)
            {
                json.WriteStartObject();
                json.WriteString("code", diagnostic.Code);
                json.WriteString("severity", diagnostic.Severity.ToString().ToLowerInvariant());
                json.WriteString("message", diagnostic.Message);
                Optional(json, "location", diagnostic.Location);
                Optional(json, "rule", diagnostic.Rule);
                if (diagnostic.Plans.Count > 0) Strings(json, "plans", diagnostic.Plans);
                Optional(json, "resolution", diagnostic.Resolution);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>The report as Markdown, for a review.</summary>
    public static string Markdown(DesignSet set)
    {
        var text = new StringBuilder("# Design trace\n\n");
        text.Append($"Rules {Rules.Version}, SysML reader {SysmlReader.Version}, XMI writer {Xmi.Version}.{(set.IsBlocked ? " **Blocked: an error below stops every write.**" : "")}\n\n");
        text.Append("## Units, in build order\n\n| Unit | Kind | Resource | Imports | Usages | Targets |\n| --- | --- | --- | --- | --- | --- |\n");
        foreach (var unit in set.Allocation.BuildOrder)
        {
            var plan = set.Allocation.Plans.FirstOrDefault(plan => plan.Plan.Id == unit);
            var package = set.Allocation.Packages.FirstOrDefault(package => package.Package.Id == unit);
            text.Append($"| {unit} | {(plan == null ? "package" : "plan")} | {DesignSet.FileOf(plan?.Plan.Name ?? package!.Package.Name)} | {string.Join(", ", (plan?.Imports ?? package!.Imports).Select(import => import.Package.Id))} | " +
                $"{string.Join(", ", plan?.Usages.Select(usage => usage.Identity) ?? [])} | {string.Join(", ", plan?.Plan.Targets ?? [])} |\n");
        }
        var outside = set.Allocation.Dispositions.Where(pair => pair.Value != Disposition.Software).ToArray();
        if (outside.Length > 0)
        {
            text.Append("\n## Outside the designs\n\n");
            foreach (var (part, disposition) in outside) text.Append($"- `{part.Identity}` ({part.QualifiedName}) is {disposition.ToString().ToLowerInvariant()}.\n");
            foreach (var exclusion in set.Allocation.Exclusions) text.Append($"- `{exclusion.Element}` is not realized: {exclusion.Reason}.\n");
        }
        text.Append("\n## Requirements\n\n");
        foreach (var requirement in set.Requirements)
        {
            text.Append($"### {requirement.Id}{(requirement.Name == null ? "" : $" · {requirement.Name}")}\n\n");
            if (requirement.Text != null) text.Append($"> {requirement.Text.ReplaceLineEndings(" ")}\n\n");
            foreach (var realization in requirement.Realizations)
                text.Append($"- Satisfied by `{realization.Action}`, allocated to `{realization.Usage}` of plan {realization.Plan}, realized by `{realization.Target}`{(realization.Operation == null ? "" : $", bound to `{realization.Operation}`")}.\n");
            foreach (var unrealized in requirement.Unrealized) text.Append($"- Satisfied without an operation: {unrealized}.\n");
            if (requirement.Realizations.Count == 0 && requirement.Unrealized.Count == 0) text.Append("- Nothing satisfies it in the system.\n");
            foreach (var verification in requirement.Verifications)
            {
                text.Append($"- Verified by `{verification.Id}`: **pending**. Only a run against a build gives a verdict.\n");
                for (var step = 0; step < verification.Scenario.Count; step++)
                {
                    var message = verification.Scenario[step];
                    text.Append($"  {step + 1}. {message.From ?? "?"} sends {message.Name ?? message.Id}{(message.Payload == null ? "" : $" ({message.Payload.Split("::")[^1]})")} to {message.To ?? "?"}.\n");
                }
                if (verification.Interactions.Count > 0) text.Append($"  Drawn as {string.Join(", ", verification.Interactions.Select(interaction => $"`{interaction}`"))}.\n");
            }
            text.Append('\n');
        }
        text.Append("## Correspondences\n\n| Source | Path | Role | Outcome | Target | Rule |\n| --- | --- | --- | --- | --- | --- |\n");
        foreach (var correspondence in set.Correspondences)
            text.Append($"| `{correspondence.Source}` | {string.Join(" / ", correspondence.Path)} | {correspondence.Role} | {Shown(correspondence.Outcome)} | " +
                $"{(correspondence.Target == null ? correspondence.Note : $"`{correspondence.Target}`{(correspondence.Binding == null ? "" : $" = `{correspondence.Binding}`")}")} | {correspondence.Rule} |\n");
        if (set.Diagnostics.Count > 0)
        {
            text.Append("\n## Diagnostics\n\n");
            foreach (var diagnostic in set.Diagnostics) text.Append($"- {diagnostic}\n");
        }
        return text.ToString();
    }

    private static string Shown(Outcome outcome) => outcome switch { Outcome.SourceOnly => "source only", _ => outcome.ToString().ToLowerInvariant() };

    private static void Optional(Utf8JsonWriter json, string name, string? value)
    {
        if (value != null) json.WriteString(name, value);
    }

    private static void Strings(Utf8JsonWriter json, string name, IEnumerable<string> values)
    {
        json.WriteStartArray(name);
        foreach (var value in values) json.WriteStringValue(value);
        json.WriteEndArray();
    }
}

/// <summary>
/// What is compared from one derivation to the next: the facts of the UML resources, the source and the binding of
/// each element, and what realizes and verifies each requirement. A baseline holds these and nothing else.
/// </summary>
public static class DesignFacts
{
    /// <summary>The resource that stands for the system in the keys, for what stays there: the requirements.</summary>
    public const string System = "(system)";

    /// <summary>The fields that a correspondence adds to its target: the identity of the source after its path, and the RaC operation that it binds.</summary>
    public const string Source = "@source", Binding = "@binding";

    public static SortedDictionary<string, SortedDictionary<string, string>> Of(DesignSet set)
    {
        var facts = UmlFacts.Of(set.Resources);
        foreach (var correspondence in set.Correspondences.Where(correspondence => correspondence.Target != null && facts.ContainsKey(correspondence.Target)))
        {
            var fields = facts[correspondence.Target!];
            var source = string.Join('/', correspondence.Path.Append(correspondence.Source));
            fields[Source] = fields.TryGetValue(Source, out var other) ? $"{other} {source}" : source;
            if (correspondence.Binding != null) fields[Binding] = correspondence.Binding;
        }
        facts[$"{System}#system"] = new(StringComparer.Ordinal) { [UmlFacts.Metaclass] = "System" };
        foreach (var requirement in set.Requirements)
        {
            var fields = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                [UmlFacts.Metaclass] = "Requirement", [UmlFacts.Owner] = "system", [UmlFacts.Role] = "requirement",
                ["realizedBy"] = string.Join(' ', requirement.Realizations.Select(realization => realization.Target)),
                ["verifiedBy"] = string.Join(' ', requirement.Verifications.Select(verification => verification.Id))
            };
            if (requirement.Name != null) fields["name"] = requirement.Name;
            if (requirement.ShortName != null) fields["shortName"] = requirement.ShortName;
            if (requirement.Text != null) fields["text"] = requirement.Text;
            if (requirement.SatisfiedBy.Count > 0) fields["satisfiedBy"] = string.Join(' ', requirement.SatisfiedBy.Select(satisfier => satisfier.Id).Distinct().Order(StringComparer.Ordinal));
            foreach (var (attribute, value) in requirement.Classification) fields[attribute] = value;
            facts[$"{System}#{requirement.Id}"] = fields;
        }
        // The verification cases stay in the system too, with what they verify.
        foreach (var verification in set.Requirements.SelectMany(requirement => requirement.Verifications.Select(verification => (Requirement: requirement.Id, Verification: verification)))
                     .GroupBy(pair => pair.Verification.Id, StringComparer.Ordinal))
        {
            var first = verification.First().Verification;
            var fields = new SortedDictionary<string, string>(StringComparer.Ordinal)
            {
                [UmlFacts.Metaclass] = "Verification", [UmlFacts.Owner] = "system", [UmlFacts.Role] = "verification",
                ["verifies"] = string.Join(' ', verification.Select(pair => pair.Requirement).Distinct().Order(StringComparer.Ordinal))
            };
            if (first.Name != null) fields["name"] = first.Name;
            if (first.ShortName != null) fields["shortName"] = first.ShortName;
            if (first.Text != null) fields["text"] = first.Text;
            facts[$"{System}#{verification.Key}"] = fields;
        }
        return facts;
    }
}
