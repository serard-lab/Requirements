using RaC.Interchange.Sysml;
using RaC.Interchange.Uml;

namespace RaC.Modeling.Transformations;

/// <summary>What became of a fact of the system in the designs.</summary>
public enum Outcome
{
    /// <summary>UML says the same thing.</summary>
    Exact,
    /// <summary>UML says it through a convention of RaC, which the rule names.</summary>
    Convention,
    /// <summary>It stays in the system, and the designs only point to it.</summary>
    SourceOnly,
    /// <summary>No rule can say it, and what depends on it is not written.</summary>
    Blocked
}

/// <summary>
/// One fact of the system and the UML element that stands for it in one design: what a later derivation compares,
/// and what a change of either side is traced through.
/// </summary>
/// <param name="Source">The identity of the SysML element.</param>
/// <param name="Role">What the target is for the source, such as component, port, handler or operation.</param>
/// <param name="Rule">The rule that made the target, with its version.</param>
public sealed record Correspondence(string Source, string Role, Outcome Outcome, string Rule)
{
    /// <summary>The identities of the usages that lead to the source, outermost first: what tells two uses of one definition apart.</summary>
    public IReadOnlyList<string> Path { get; init; } = [];

    /// <summary>The ID of the plan or of the shared package. Null for a fact of the whole system.</summary>
    public string? Unit { get; init; }

    /// <summary>The UML element, as resource#id. Null when nothing was made.</summary>
    public string? Target { get; init; }

    /// <summary>The qualified ID of the RaC operation that the source binds, such as SAGA:OP-HANDLE, or null.</summary>
    public string? Binding { get; init; }

    /// <summary>Where the source is written, as file(line,column).</summary>
    public string? Location { get; init; }

    /// <summary>Why, for a fact that stays in the system or is blocked.</summary>
    public string? Note { get; init; }
}

/// <summary>An action that satisfies a requirement, and the UML operation that realizes the action.</summary>
/// <param name="Action">The identity of the action usage.</param>
/// <param name="Usage">The identity of the part usage that the action is allocated to.</param>
/// <param name="Target">The UML operation, as resource#id.</param>
/// <param name="Operation">The qualified ID of the RaC operation that the action binds, or null.</param>
public sealed record Realization(string Action, string Usage, string Plan, string Target, string? Operation);

/// <summary>A verification case of the system. It has no verdict: only a run against a build gives one.</summary>
public sealed record PendingVerification(string Id, string? Name, string? Text, string Location)
{
    public string? ShortName { get; init; }

    /// <summary>The qualified name of the package that declares the verification case.</summary>
    public string? Package { get; init; }

    /// <summary>The messages of the verification case, in the order of its successions. Empty when it declares none.</summary>
    public IReadOnlyList<ScenarioMessage> Scenario { get; init; } = [];

    /// <summary>The interactions that stand for the scenario in the plans that realize what it verifies, as resource#id.</summary>
    public IReadOnlyList<string> Interactions { get; init; } = [];
}

/// <summary>A message of a scenario: what one part sends to another.</summary>
/// <param name="Id">The identity of the message usage.</param>
/// <param name="Payload">The qualified name of the definition that it carries, or null.</param>
/// <param name="From">The name of the part that sends it, or null.</param>
/// <param name="To">The name of the part that receives it, or null.</param>
public sealed record ScenarioMessage(string Id, string? Name, string? Payload, string? From, string? To);

/// <summary>What satisfies a requirement in the system, such as an action usage.</summary>
public sealed record Satisfier(string Id, string? Name, string Keyword)
{
    /// <summary>Where it is declared, as file(line,column).</summary>
    public string? Location { get; init; }

    /// <summary>The qualified name of the package that declares it.</summary>
    public string? Package { get; init; }
}

/// <summary>
/// A requirement, which stays in the system with its statement, and what the designs hold for it: from the
/// requirement through its satisfaction and the allocation of the action to an operation.
/// </summary>
/// <param name="Unrealized">The identities of what satisfies the requirement without an operation in a plan, each with the reason.</param>
public sealed record RequirementTrace(string Id, string? ShortName, string? Name, string? Text, string? Subject, string Location,
    IReadOnlyList<Realization> Realizations, IReadOnlyList<string> Unrealized, IReadOnlyList<PendingVerification> Verifications)
{
    /// <summary>
    /// What Rac::Requirement says of the requirement, by attribute: kind, quality, level, priority, status, version
    /// and rationale, each only when it is given. An enumeration gives the name of its literal, such as Could.
    /// </summary>
    public IReadOnlyDictionary<string, string> Classification { get; init; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Everything that satisfies the requirement in the system, realized by an operation or not.</summary>
    public IReadOnlyList<Satisfier> SatisfiedBy { get; init; } = [];

    /// <summary>The qualified name of the package that declares the requirement.</summary>
    public string? Package { get; init; }
}

/// <summary>The designs of one system: a UML resource for each shared package and each plan, and how they came about.</summary>
public sealed class DesignSet
{
    internal DesignSet(SystemAllocation allocation)
    {
        Allocation = allocation;
    }

    public SystemAllocation Allocation { get; }

    /// <summary>The shared packages and the plans, each after what it imports. Empty when the allocation is blocked.</summary>
    public IReadOnlyList<UmlResource> Resources { get; internal set; } = [];

    public IReadOnlyList<Correspondence> Correspondences { get; internal set; } = [];
    public IReadOnlyList<RequirementTrace> Requirements { get; internal set; } = [];

    /// <summary>Those of the allocation, then those of the derivation.</summary>
    public IReadOnlyList<ModelDiagnostic> Diagnostics { get; internal set; } = [];

    public bool IsBlocked => Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>The file of the resource of a plan or of a shared package, from its name.</summary>
    public static string FileOf(string name) => $"{name}.uml";

    /// <summary>The resource of a plan or of a shared package, by ID, or null.</summary>
    public UmlResource? Resource(string unit) => Resources.FirstOrDefault(resource => resource.Root.Id == unit);
}

/// <summary>Derives the UML designs of a system that was split into software (§3 of PLAN.RAC.MODELING.md).</summary>
public static class SysmlToUml
{
    private static readonly Dictionary<string, string> Primitives = new(StringComparer.Ordinal)
    {
        ["ScalarValues::Boolean"] = "Boolean",
        ["ScalarValues::String"] = "String",
        ["ScalarValues::Integer"] = "Integer",
        ["ScalarValues::Real"] = "Real"
    };

    public static DesignSet Derive(SystemAllocation allocation) =>
        allocation.IsBlocked ? new(allocation) { Diagnostics = allocation.Diagnostics } : new Run(allocation).Derive();

    /// <summary>
    /// The part of a derived ID that stands for a SysML element: its persistent ID, or else its qualified name. In both,
    /// what an XML ID cannot hold is replaced.
    /// </summary>
    public static string Token(SysmlElement element) =>
        string.Concat((element.Id ?? element.QualifiedName ?? element.Identity).Replace("::", ".", StringComparison.Ordinal)
            .Select(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-' or '_' ? letter : letter == ':' ? '.' : '_'));

    private sealed class Run(SystemAllocation allocation)
    {
        private readonly List<ModelDiagnostic> diagnostics = [];
        private readonly List<Correspondence> correspondences = [];
        private readonly HashSet<SysmlElement> nameBound = [];
        private readonly Dictionary<string, string> files = allocation.Manifest.Packages.Select(package => (package.Id, package.Name))
            .Concat(allocation.Manifest.Plans.Select(plan => (plan.Id, plan.Name))).ToDictionary(unit => unit.Id, unit => DesignSet.FileOf(unit.Name), StringComparer.Ordinal);

        // The UML operation that realizes each obligation, as resource#id.
        private readonly Dictionary<SysmlElement, string> operations = [];

        // The operation of a plan that a part usage receives or sends a message definition through, by ID in the plan.
        private readonly Dictionary<(SysmlElement Usage, SysmlElement Message), string> receivers = [], senders = [];

        public DesignSet Derive()
        {
            var resources = new Dictionary<string, UmlResource>(StringComparer.Ordinal);
            foreach (var package in allocation.Packages) resources[package.Package.Id] = Package(package);
            foreach (var plan in allocation.Plans) resources[plan.Plan.Id] = Plan(plan);
            foreach (var (part, disposition) in allocation.Dispositions.Where(pair => pair.Value != Disposition.Software))
                Record(part, "boundary", Outcome.SourceOnly, "boundary", note: $"{disposition.ToString().ToLowerInvariant()}: no design is derived for it");
            foreach (var exclusion in allocation.Exclusions)
                correspondences.Add(new(exclusion.Element, "responsibility", Outcome.SourceOnly, Rules.Named("allocated-action")) { Note = exclusion.Reason });
            var requirements = Requirements();

            var ordered = allocation.BuildOrder.Select(unit => resources[unit]).ToArray();
            foreach (var problem in UmlFacts.Problems(ordered))
                diagnostics.Add(new("uml-invalid", DiagnosticSeverity.Error, problem) { Resolution = "Two elements of the system give one UML element: give each a persistent ID, or another name." });
            return new(allocation)
            {
                Resources = ordered,
                Correspondences = correspondences,
                Requirements = requirements,
                Diagnostics = [.. allocation.Diagnostics, .. diagnostics]
            };
        }

        // ---- Shared packages ----

        private UmlResource Package(PackageUnit unit)
        {
            var id = unit.Package.Id;
            var package = Uml.Package(id, unit.Package.Name);
            foreach (var import in unit.Imports) package.Add("packageImport", Uml.PackageImport($"{id}.import.{import.Package.Id}", new(files[import.Package.Id], import.Package.Id)));
            foreach (var item in unit.Items) package.Add("packagedElement", Classifier(id, item));
            return new(files[id], package);
        }

        // An item, an attribute definition or an enumeration, in the unit that owns it.
        private UmlElement Classifier(string unit, SysmlElement definition)
        {
            var id = $"{unit}.type.{Token(definition)}";
            if (definition.Keyword == "enum def")
            {
                var enumeration = Uml.Enumeration(id, definition.Name!).Document(definition.Documentation);
                Record(definition, "enumeration", Outcome.Exact, "enumeration-to-enumeration", unit, id);
                foreach (var literal in definition.Members.Where(member => member.Keyword == "enum" && member.Name != null))
                {
                    var made = Uml.Literal($"{unit}.literal.{Token(literal)}", literal.Name!).Document(literal.Documentation);
                    enumeration.Add("ownedLiteral", made);
                    Record(literal, "literal", Outcome.Exact, "enumeration-to-enumeration", unit, made.Id);
                }
                return enumeration;
            }
            var type = Uml.DataType(id, definition.Name!).Set("isAbstract", definition.IsAbstract ? "true" : null).Document(definition.Documentation);
            Record(definition, "data type", Outcome.Exact, "item-to-data-type", unit, id);
            foreach (var general in definition.Specializes)
                if (Type(unit, general, definition) is { } reference) type.Add("generalization", Uml.Generalization($"{id}.general.{Token(general)}", reference));
            foreach (var attribute in definition.Members.Where(member => member.Keyword is "attribute" or "item" && member.Name != null))
            {
                if (Type(unit, attribute.Type, attribute) is not { } reference) continue;
                var property = Typed(Uml.Property($"{unit}.property.{Token(attribute)}", attribute.Name!, reference), attribute);
                type.Add("ownedAttribute", property);
                Record(attribute, "property", Outcome.Exact, "attribute-to-property", unit, property.Id);
            }
            return type;
        }

        // The bounds and the documentation that a property or a parameter takes from a feature.
        private static UmlElement Typed(UmlElement element, SysmlElement feature) =>
            element.Bounds(feature.Multiplicity.Lower, feature.Multiplicity.Upper, feature.Multiplicity.IsOrdered, feature.Multiplicity.IsUnique)
                .Set("isReadOnly", feature.IsReadOnly ? "true" : null).Set("isDerived", feature.IsDerived ? "true" : null).Document(feature.Documentation);

        // What a feature of a unit is typed by: a primitive of UML, or a type of this unit or of a package that it imports.
        private UmlReference? Type(string unit, SysmlElement? type, SysmlElement feature)
        {
            if (type == null)
            {
                Block(feature, "unsupported-type", $"{Shown(feature)} has no type, so no UML element can be typed by it.", unit, "Give it a type after a colon.");
                return null;
            }
            if (type.IsLibrary)
            {
                if (Primitives.TryGetValue(type.QualifiedName ?? "", out var primitive)) return Uml.Primitive(primitive);
                Block(feature, "unsupported-type", $"{Shown(feature)} is typed by {type.QualifiedName}, which has no primitive type in UML that keeps its bounds.", unit,
                    $"Use one of {string.Join(", ", Primitives.Keys)}, or an attribute definition of the system.");
                return null;
            }
            if (allocation.Owners.TryGetValue(type, out var owner)) return new(owner == unit ? null : files[owner], $"{owner}.type.{Token(type)}");
            Block(feature, "unsupported-type", $"{Shown(feature)} is typed by {type.QualifiedName}, a {type.Keyword}. Only an item, an attribute definition or an enumeration becomes a UML type.", unit);
            return null;
        }

        // ---- Plans ----

        private UmlResource Plan(PlanUnit plan)
        {
            var unit = plan.Plan.Id;
            var model = Uml.Model(unit, plan.Plan.Name);
            foreach (var import in plan.Imports) model.Add("packageImport", Uml.PackageImport($"{unit}.import.{import.Package.Id}", new(files[import.Package.Id], import.Package.Id)));
            foreach (var type in plan.Types) model.Add("packagedElement", Classifier(unit, type));

            // A component takes the name of its definition, unless two usages of the plan share it.
            var names = plan.Usages.ToDictionary(usage => usage, usage => usage.Type?.Name is { } name && plan.Usages.Count(other => other.Type == usage.Type) == 1 ? name : Pascal(usage.Name!));
            // An interface takes the name of the port's definition, unless two ports of the plan share it.
            var ports = plan.Usages.SelectMany(usage => usage.Features().Where(feature => feature.Keyword == "port").Select(port => (Usage: usage, Port: port))).ToArray();
            foreach (var usage in plan.Usages)
                Component(model, plan, usage, names[usage], port => port.Type?.Name is { } name && ports.Count(other => other.Port.Type == port.Type) == 1 ? name : names[usage] + Pascal(port.Name!));

            var flows = allocation.Flows.Where(flow => plan.Usages.Contains(flow.Source.Part) || plan.Usages.Contains(flow.Target.Part)).ToArray();
            var peers = flows.SelectMany(flow => new[] { flow.Source.Part, flow.Target.Part }).Where(part => !plan.Usages.Contains(part)).Distinct().ToArray();
            if (peers.Length > 0)
            {
                // What the plan talks to stands in its own model, so that two designs never need each other to be read.
                var context = Uml.Package($"{unit}.context", "Context");
                foreach (var peer in peers)
                {
                    var id = $"{unit}.context.{Token(peer)}";
                    context.Add("packagedElement", allocation.Dispositions.GetValueOrDefault(peer) == Disposition.Software ? Uml.Component(id, Pascal(peer.Name!)) : Uml.Actor(id, Pascal(peer.Name!)));
                    Record(peer, "context", Outcome.Convention, "peer-to-context", unit, id);
                }
                model.Add("packagedElement", context);
            }
            foreach (var flow in flows)
            {
                UmlReference End(FlowEnd end) => new(null, plan.Usages.Contains(end.Part) ? $"{unit}.port.{Token(end.Part)}.{Token(end.Port)}" : $"{unit}.context.{Token(end.Part)}");
                if (Type(unit, flow.Payload, flow.Flow) is not { } conveyed) continue;
                var made = Uml.InformationFlow($"{unit}.flow.{Token(flow.Flow)}", flow.Flow.Name, conveyed, End(flow.Source), End(flow.Target)).Document(flow.Flow.Documentation);
                model.Add("packagedElement", made);
                Record(flow.Flow, "flow", Outcome.Convention, "flow-to-information-flow", unit, made.Id);
            }
            foreach (var verification in Scenarios(plan)) Interaction(model, plan, verification);
            return new(files[unit], model);
        }

        private void Component(UmlElement model, PlanUnit plan, SysmlElement usage, string name, Func<SysmlElement, string> stem)
        {
            var unit = plan.Plan.Id;
            var component = Uml.Component($"{unit}.component.{Token(usage)}", name).Document(usage.Documentation ?? usage.Type?.Documentation);
            Record(usage, "component", Outcome.Convention, "part-to-component", unit, component.Id);
            var features = usage.Features();

            foreach (var attribute in features.Where(feature => feature.Keyword == "attribute"))
            {
                if (Type(unit, attribute.Type, attribute) is not { } reference) continue;
                var property = Typed(Uml.Property($"{unit}.property.{Token(usage)}.{Token(attribute)}", attribute.Name!, reference), attribute);
                component.Add("ownedAttribute", property);
                Record(attribute, "property", Outcome.Exact, "attribute-to-property", unit, property.Id, [usage]);
            }

            foreach (var port in features.Where(feature => feature.Keyword == "port"))
            {
                var scope = $"{Token(usage)}.{Token(port)}";
                UmlElement? input = null, output = null;
                foreach (var feature in port.Type?.Features().Where(feature => feature.Direction != null) ?? [])
                {
                    if (Type(unit, feature.Type, feature) is not { } message) continue;
                    switch (SystemAllocation.Direction(port, feature))
                    {
                        case "in":
                            // What the part receives: an operation that the component provides, and that an allocated handler names.
                            input ??= Uml.Interface($"{unit}.provided.{scope}", $"{stem(port)}Input");
                            var handlers = plan.Obligations.Where(obligation => obligation.Flow != null && allocation.Flows.Any(flow =>
                                flow.Flow == obligation.Flow && flow.Target.Part == usage && flow.Target.Port == port && flow.Target.Feature == feature)).ToArray();
                            if (handlers.Length > 1)
                            {
                                Block(handlers[1].Action, "multiple-handlers", $"{string.Join(" and ", handlers.Select(handler => handler.Action.Name))} both handle what {usage.Name}.{port.Name}.{feature.Name} receives.", unit,
                                    "One action handles a message. It may call others.");
                                continue;
                            }
                            var handler = handlers.FirstOrDefault()?.Action;
                            var parameter = handler?.Features().FirstOrDefault(each => each.Direction == "in");
                            var handling = Uml.Operation($"{unit}.handler.{scope}.{Token(feature)}", handler?.Name ?? feature.Name!).Document(handler?.Documentation ?? handler?.Type?.Documentation ?? feature.Documentation);
                            handling.Add("ownedParameter", Typed(Uml.Parameter($"{handling.Id}.message", parameter?.Name ?? "message", "in", message), feature));
                            input.Add("ownedOperation", handling);
                            if (feature.Type != null) receivers.TryAdd((usage, feature.Type), handling.Id);
                            Record(feature, "handler", Outcome.Convention, "port-feature-to-operation", unit, handling.Id, [usage, port]);
                            if (handler != null)
                            {
                                operations[handler] = $"{files[unit]}#{handling.Id}";
                                Record(handler, "handler", Outcome.Convention, "message-to-handler", unit, handling.Id, [usage]);
                            }
                            break;
                        case "out":
                            // What the part sends: an operation that the component requires of whoever carries the message.
                            output ??= Uml.Interface($"{unit}.required.{scope}", $"{stem(port)}Output");
                            var sending = Uml.Operation($"{unit}.sender.{scope}.{Token(feature)}", feature.Name!).Document(feature.Documentation);
                            sending.Add("ownedParameter", Typed(Uml.Parameter($"{sending.Id}.message", "message", "in", message), feature));
                            output.Add("ownedOperation", sending);
                            if (feature.Type != null) senders.TryAdd((usage, feature.Type), sending.Id);
                            Record(feature, "sender", Outcome.Convention, "port-feature-to-operation", unit, sending.Id, [usage, port]);
                            break;
                        default:
                            Block(feature, "unsupported-direction", $"{port.Type!.Name}.{feature.Name} is {feature.Direction}. A message is sent or received, not both.", unit, "Declare one feature for each direction.");
                            break;
                    }
                }
                if (input == null && output == null)
                {
                    Record(port, "port", Outcome.SourceOnly, "port-to-port", unit, path: [usage], note: "the port carries no message that RaC maps");
                    continue;
                }
                if (input != null) model.Add("packagedElement", input);
                if (output != null) model.Add("packagedElement", output);
                // A port is typed by what it provides. When it also sends, that interface uses the one that it requires.
                if (input != null && output != null) model.Add("packagedElement", Uml.Usage($"{unit}.requires.{scope}", new(null, input.Id), new(null, output.Id)));
                var made = Uml.Port($"{unit}.port.{scope}", port.Name!, new(null, (input ?? output)!.Id), conjugated: input == null).Document(port.Documentation);
                component.Add("ownedAttribute", made);
                Record(port, "port", Outcome.Convention, "port-to-port", unit, made.Id, [usage]);
            }

            foreach (var obligation in plan.Obligations.Where(obligation => obligation.Usage == usage && obligation.Flow == null))
            {
                var action = obligation.Action;
                var parameters = action.Features().Where(feature => feature.Direction != null).ToArray();
                if (parameters.Count(parameter => parameter.Direction == "out") > 1)
                {
                    Block(action, "multiple-outputs", $"The action {action.QualifiedName} has {parameters.Count(parameter => parameter.Direction == "out")} outputs, and an operation returns one value.", unit,
                        "Group the outputs in one item definition. RaC has no policy yet for several outputs.");
                    continue;
                }
                var operation = Uml.Operation($"{unit}.operation.{Token(action)}", action.Name!).Document(action.Documentation ?? action.Type?.Documentation);
                var typed = true;
                foreach (var parameter in parameters)
                {
                    if (Type(unit, parameter.Type, parameter) is not { } reference)
                    {
                        typed = false;
                        continue;
                    }
                    var made = Typed(Uml.Parameter($"{unit}.parameter.{Token(action)}.{Token(parameter)}", parameter.Name!, parameter.Direction == "out" ? "return" : parameter.Direction!, reference), parameter);
                    operation.Add("ownedParameter", made);
                    Record(parameter, "parameter", Outcome.Exact, "call-to-operation", unit, made.Id, [usage, action]);
                }
                if (!typed) continue;
                component.Add("ownedOperation", operation);
                operations[action] = $"{files[unit]}#{operation.Id}";
                Record(action, "operation", Outcome.Exact, "call-to-operation", unit, operation.Id, [usage], binding: obligation.Operation);
            }

            foreach (var exhibited in features.Where(feature => feature.Keyword == "state" && feature.Type?.Keyword == "state def"))
                if (Machine(model, unit, usage, exhibited) is { } machine) component.Add("ownedBehavior", machine);
            model.Add("packagedElement", component);
        }

        // ---- Behavior ----

        // A state that a part exhibits: a state machine of its component, whose transitions are triggered by the calls of
        // the operations that receive what they accept. The guard stays a SysML text: RaC evaluates no expression.
        private UmlElement? Machine(UmlElement model, string unit, SysmlElement usage, SysmlElement exhibited)
        {
            var definition = exhibited.Type!;
            var id = $"{unit}.machine.{Token(usage)}.{Token(exhibited)}";
            var machine = new UmlElement("StateMachine", id, definition.Name).Document(exhibited.Documentation ?? definition.Documentation);
            var blocked = false;
            foreach (var parameter in definition.Features().Where(feature => feature.Direction != null))
            {
                if (Type(unit, parameter.Type, parameter) is not { } reference) continue;
                var made = Typed(Uml.Parameter($"{id}.parameter.{Token(parameter)}", parameter.Name!, parameter.Direction!, reference), parameter);
                machine.Add("ownedParameter", made);
                Record(parameter, "parameter", Outcome.Exact, "state-to-state-machine", unit, made.Id, [usage, exhibited]);
            }
            var region = new UmlElement("Region", $"{id}.region");
            machine.Add("region", region);
            var states = new Dictionary<SysmlElement, string>();
            foreach (var state in definition.Members.Where(member => member.Keyword == "state"))
            {
                var made = new UmlElement("State", $"{id}.state.{Token(state)}", state.Name).Document(state.Documentation);
                // What the state performs: its entry, do and exit behaviors, each an activity that calls the activity of
                // the action definition that types the action.
                foreach (var action in state.Members.Where(member => member.Behavior != null))
                {
                    var behavior = new UmlElement("Activity", $"{made.Id}.{action.Behavior}", action.Name).Document(action.Documentation);
                    if (action.Type is { Keyword: "action def" } performed)
                        behavior.Add("node", new UmlElement("CallBehaviorAction", $"{behavior.Id}.call", performed.Name).Refer("behavior", new(null, Activity(model, unit, performed, usage, exhibited))));
                    made.Add(action.Behavior switch { "entry" => "entry", "do" => "doActivity", _ => "exit" }, behavior);
                    Record(action, $"{action.Behavior} behavior", Outcome.Exact, "action-to-behavior", unit, behavior.Id, [usage, exhibited, state]);
                }
                region.Add("subvertex", made);
                states[state] = made.Id;
                Record(state, "state", Outcome.Exact, "state-to-state-machine", unit, made.Id, [usage, exhibited]);
            }
            var entries = definition.Members.Where(member => member.Keyword == "entry").ToArray();
            if (entries.Length > 1)
            {
                Block(entries[1], "multiple-entries", $"{Shown(definition)} enters {entries.Length} states first. A state machine starts in one.", unit, "Keep one entry; then.");
                blocked = true;
            }
            else if (entries.Length == 1 && entries[0].Target?.Last is { } first && states.TryGetValue(first, out var firstState))
            {
                // UML starts a region at its initial pseudostate, and leaves it at once for the first state.
                var initial = new UmlElement("Pseudostate", $"{id}.initial");
                region.Add("subvertex", initial);
                var made = new UmlElement("Transition", $"{id}.entry").Refer("source", new(null, initial.Id)).Refer("target", new(null, firstState));
                region.Add("transition", made);
                Record(entries[0], "initial", Outcome.Exact, "state-to-state-machine", unit, made.Id, [usage, exhibited]);
            }
            foreach (var transition in definition.Members.Where(member => member.Keyword == "transition"))
            {
                if (transition.Source?.Last is not { } source || !states.TryGetValue(source, out var from) || transition.Target?.Last is not { } target || !states.TryGetValue(target, out var to))
                {
                    Block(transition, "unsupported-transition", $"{Shown(transition)} goes between states that {Shown(definition)} does not declare.", unit, "Name two states of the same state definition.");
                    blocked = true;
                    continue;
                }
                var made = new UmlElement("Transition", $"{id}.transition.{Token(transition)}", transition.Name).Refer("source", new(null, from)).Refer("target", new(null, to)).Document(transition.Documentation);
                if (transition.Payload is { } accepted)
                {
                    if (!receivers.TryGetValue((usage, accepted), out var handler))
                    {
                        Block(transition, "unreceived-trigger", $"{Shown(transition)} accepts {accepted.Name}, which no port of {usage.Name} receives.", unit,
                            $"Accept what a port of {usage.Name} receives, or give the port an in item of {accepted.Name}.");
                        blocked = true;
                        continue;
                    }
                    // One call event for each operation, shared by every transition that the operation triggers.
                    var occurrence = $"{unit}.event.{handler[(unit.Length + 1)..]}";
                    if (!model.Owned("packagedElement").Any(element => element.Id == occurrence))
                        model.Add("packagedElement", new UmlElement("CallEvent", occurrence).Refer("operation", new(null, handler)));
                    made.Add("trigger", new UmlElement("Trigger", $"{made.Id}.trigger", transition.Value?.Name is { Length: > 0 } parameter ? parameter : null).Refer("event", new(null, occurrence)));
                }
                if (transition.Value is { Text: { } condition })
                {
                    // UML 2.5.1 owns the guard of a transition: it subsets the rules of the transition.
                    made.Add("guard", new UmlElement("Constraint", $"{made.Id}.guard")
                        .Add("specification", new UmlElement("OpaqueExpression", $"{made.Id}.guard.expression").Set("body", condition).Set("language", "SysML")));
                }
                region.Add("transition", made);
                Record(transition, "transition", Outcome.Convention, "transition-to-transition", unit, made.Id, [usage, exhibited]);
            }
            if (blocked) return null;
            Record(exhibited, "state machine", Outcome.Convention, "state-to-state-machine", unit, id, [usage]);
            return machine;
        }

        // An action definition that a state performs: an activity of the plan, once, whose actions follow the successions of
        // the definition, from an initial node to the actions that none follows, and from those to a final node. Without
        // a succession, several actions have no order: the activity has no flow, and a warning says so.
        private string Activity(UmlElement model, string unit, SysmlElement definition, SysmlElement usage, SysmlElement exhibited)
        {
            var id = $"{unit}.activity.{Token(definition)}";
            if (model.Owned("packagedElement").Any(element => element.Id == id)) return id;
            var activity = new UmlElement("Activity", id, definition.Name).Document(definition.Documentation);
            var steps = definition.Members.Where(member => member.Keyword == "action").ToArray();
            var nodes = new Dictionary<SysmlElement, UmlElement>();
            foreach (var step in steps)
                nodes[step] = new UmlElement("OpaqueAction", $"{id}.action.{Token(step)}", step.Name).Document(step.Documentation);
            var successions = definition.Members.Where(member => member.Keyword == "succession"
                && member.Source?.Last is { } from && nodes.ContainsKey(from) && member.Target?.Last is { } to && nodes.ContainsKey(to)).ToArray();
            var flows = new List<(UmlElement Flow, SysmlElement? Succession)>();
            UmlElement Flow(string flow, UmlElement from, UmlElement to) => new UmlElement("ControlFlow", flow).Refer("source", new(null, from.Id)).Refer("target", new(null, to.Id));
            if (steps.Length == 1 || successions.Length > 0)
            {
                var initial = new UmlElement("InitialNode", $"{id}.initial");
                var final = new UmlElement("ActivityFinalNode", $"{id}.final");
                activity.Add("node", initial);
                foreach (var step in steps) activity.Add("node", nodes[step]);
                activity.Add("node", final);
                foreach (var first in steps.Where(step => successions.All(succession => succession.Target!.Last != step)))
                    flows.Add((Flow($"{id}.start.{Token(first)}", initial, nodes[first]), null));
                for (var index = 0; index < successions.Length; index++)
                {
                    var succession = successions[index];
                    // A succession has no name as a rule: it is known by its place among those of the definition.
                    var flow = succession.Name != null || succession.Id != null ? $"{id}.flow.{Token(succession)}" : $"{id}.flow.{index + 1}";
                    flows.Add((Flow(flow, nodes[succession.Source!.Last], nodes[succession.Target!.Last]), succession));
                }
                foreach (var last in steps.Where(step => successions.All(succession => succession.Source!.Last != step)))
                    flows.Add((Flow($"{id}.end.{Token(last)}", nodes[last], final), null));
            }
            else
            {
                foreach (var step in steps) activity.Add("node", nodes[step]);
                if (steps.Length > 1)
                    diagnostics.Add(new("unordered-actions", DiagnosticSeverity.Warning, $"{Shown(definition)} has {steps.Length} actions and no succession between them, so the activity does not say their order.")
                    {
                        Location = definition.NameSpan.ToString(), Plans = [unit], Rule = Rules.Named("action-to-activity"), Resolution = "Order them with first a then b;."
                    });
            }
            foreach (var (flow, succession) in flows)
            {
                activity.Add("edge", flow);
                if (succession != null) Record(succession, "control flow", Outcome.Exact, "action-to-activity", unit, flow.Id, [usage, exhibited, definition]);
            }
            foreach (var step in steps) Record(step, "action", Outcome.Exact, "action-to-activity", unit, nodes[step].Id, [usage, exhibited, definition]);
            model.Add("packagedElement", activity);
            Record(definition, "activity", Outcome.Convention, "action-to-activity", unit, id, [usage, exhibited]);
            return id;
        }

        // The verification cases with messages that verify a requirement that an action of the plan satisfies.
        private IEnumerable<SysmlElement> Scenarios(PlanUnit plan)
        {
            var elements = allocation.Model.Elements().Where(element => !element.IsLibrary).ToArray();
            var actions = plan.Obligations.Select(obligation => obligation.Action).ToHashSet();
            var satisfied = elements.Where(element => element.Keyword == "satisfy" && element.Target?.Last is { } by && actions.Contains(by)).Select(element => element.Source?.Last).OfType<SysmlElement>().ToHashSet();
            return elements.Where(element => element.Keyword == "verify" && element.Source?.Last is { } requirement && satisfied.Contains(requirement)).Select(Verification).OfType<SysmlElement>()
                .Distinct().Where(verification => verification.Members.Any(member => member.Keyword == "message"));
        }

        // The messages of a verification case, in the order of its successions: an interaction between the parts that exchange them.
        private void Interaction(UmlElement model, PlanUnit plan, SysmlElement verification)
        {
            var unit = plan.Plan.Id;
            if (Ordered(verification) is not { } messages)
            {
                Block(verification, "unordered-scenario", $"The successions of {Shown(verification)} go round in a circle, so its messages have no order.", unit, "Remove one of the successions of the circle.");
                return;
            }
            var id = $"{unit}.scenario.{Token(verification)}";
            var interaction = new UmlElement("Interaction", id, verification.Name).Document(verification.Documentation);
            var lifelines = new Dictionary<SysmlElement, string>();
            string? Lifeline(SysmlElement message, SysmlPath? end)
            {
                if (end?.Last is not { Keyword: "part" } part)
                {
                    Block(message, "unsupported-lifeline", $"{Shown(message)} goes {(end == null ? "nowhere" : $"to or from {end.Last.Name}, a {end.Last.Keyword}")}: a message of a scenario goes from a part to a part.", unit, "Name the parts through the subject, such as system.orders.");
                    return null;
                }
                if (!lifelines.TryGetValue(part, out var lifeline))
                {
                    lifeline = lifelines[part] = $"{id}.lifeline.{Token(part)}";
                    interaction.Add("lifeline", new UmlElement("Lifeline", lifeline, part.Name));
                }
                return lifeline;
            }
            foreach (var message in messages)
            {
                if (Lifeline(message, message.Source) is not { } sender || Lifeline(message, message.Target) is not { } receiver) return;
                var made = new UmlElement("Message", $"{id}.message.{Token(message)}", message.Name).Set("messageSort", "asynchCall").Document(message.Documentation);
                // The operation that the message calls: the handler of the part that receives it, or else what the part that sends it requires.
                string? Operation(Dictionary<(SysmlElement, SysmlElement), string> operations, SysmlElement part, SysmlElement payload) =>
                    plan.Usages.Contains(part) ? operations.GetValueOrDefault((part, payload)) : null;
                if (message.Payload is { } payload && (Operation(receivers, message.Target!.Last, payload) ?? Operation(senders, message.Source!.Last, payload)) is { } signature)
                    made.Refer("signature", new(null, signature));
                var send = new UmlElement("MessageOccurrenceSpecification", $"{made.Id}.send").Refer("covered", new(null, sender)).Refer("message", new(null, made.Id));
                var receive = new UmlElement("MessageOccurrenceSpecification", $"{made.Id}.receive").Refer("covered", new(null, receiver)).Refer("message", new(null, made.Id));
                interaction.Add("fragment", send).Add("fragment", receive);
                interaction.Add("message", made.Refer("sendEvent", new(null, send.Id)).Refer("receiveEvent", new(null, receive.Id)));
                Record(message, "message", Outcome.Convention, "message-to-message", unit, made.Id, [verification]);
            }
            model.Add("packagedElement", interaction);
            Record(verification, "interaction", Outcome.Convention, "scenario-to-interaction", unit, id);
        }

        // The messages of a verification case, each after those that a succession puts first, else in the order of the text. Null for a circle.
        private static SysmlElement[]? Ordered(SysmlElement verification)
        {
            var messages = verification.Members.Where(member => member.Keyword == "message").ToList();
            var before = messages.ToDictionary(message => message, _ => new HashSet<SysmlElement>());
            foreach (var succession in verification.Members.Where(member => member.Keyword == "succession"))
                if (succession.Source?.Last is { } first && succession.Target?.Last is { } next && before.TryGetValue(next, out var preceding) && before.ContainsKey(first))
                    preceding.Add(first);
            var ordered = new List<SysmlElement>();
            while (messages.Count > 0)
            {
                var ready = messages.FirstOrDefault(message => before[message].All(ordered.Contains));
                if (ready == null) return null;
                ordered.Add(ready);
                messages.Remove(ready);
            }
            return [.. ordered];
        }

        // ---- Requirements ----

        // A requirement stays in the system. The designs hold what satisfies it: an operation, through the action and its allocation.
        private RequirementTrace[] Requirements()
        {
            var model = allocation.Model;
            var elements = model.Elements().Where(element => !element.IsLibrary).ToArray();
            var obligations = allocation.Plans.SelectMany(plan => plan.Obligations.Select(obligation => (Plan: plan, Obligation: obligation))).ToArray();
            var traces = new List<RequirementTrace>();
            foreach (var requirement in elements.Where(element => element.Keyword == "requirement"))
            {
                var realizations = new List<Realization>();
                var unrealized = new List<string>();
                var satisfiers = new List<Satisfier>();
                foreach (var satisfaction in elements.Where(element => element.Keyword == "satisfy" && element.Source?.Last == requirement && element.Target != null))
                {
                    var by = satisfaction.Target!.Last;
                    satisfiers.Add(new(by.Identity, by.Name, by.Keyword) { Location = by.NameSpan.ToString(), Package = PackageOf(by) });
                    var held = obligations.FirstOrDefault(pair => pair.Obligation.Action == by);
                    if (held.Obligation != null && operations.TryGetValue(by, out var operation))
                        realizations.Add(new(by.Identity, held.Obligation.Usage.Identity, held.Plan.Plan.Id, operation, held.Obligation.Operation));
                    else
                    {
                        var reason = allocation.Exclusions.FirstOrDefault(exclusion => exclusion.Element == by.Identity)?.Reason ?? (by.Keyword == "action" ? "no plan realizes it" : $"a {by.Keyword} has no operation");
                        unrealized.Add($"{by.Identity}: {reason}");
                    }
                    Record(satisfaction, "satisfaction", Outcome.SourceOnly, "requirement-trace", note: $"{requirement.Identity} by {by.Identity}");
                }
                var verifications = elements.Where(element => element.Keyword == "verify" && element.Source?.Last == requirement).Select(Verification).OfType<SysmlElement>().Distinct()
                    .Select(verification => new PendingVerification(verification.Identity, verification.Name, verification.Documentation, verification.NameSpan.ToString())
                    {
                        ShortName = verification.ShortName, Package = PackageOf(verification),
                        Scenario = [.. (Ordered(verification) ?? []).Select(message => new ScenarioMessage(message.Identity, message.Name, message.Payload?.QualifiedName, message.Source?.Last.Name, message.Target?.Last.Name))],
                        Interactions = [.. correspondences.Where(correspondence => correspondence.Source == verification.Identity && correspondence.Role == "interaction").Select(correspondence => correspondence.Target!)]
                    }).ToArray();
                var classification = new SortedDictionary<string, string>(StringComparer.Ordinal);
                foreach (var value in requirement.Metadata.Where(usage => usage.Type?.QualifiedName == SysmlReader.RequirementMetadata).SelectMany(usage => usage.Values))
                    if (value.Target is { Keyword: "enum", Name: { } literal }) classification[value.Name] = literal;
                    else if (value.Kind == SysmlValueKind.String) classification[value.Name] = value.Text;
                traces.Add(new(requirement.Identity, requirement.ShortName, requirement.Name, requirement.Documentation,
                    requirement.Members.FirstOrDefault(member => member.Keyword == "subject")?.Type?.QualifiedName, requirement.NameSpan.ToString(), realizations, unrealized, verifications)
                {
                    Classification = classification, SatisfiedBy = satisfiers, Package = PackageOf(requirement)
                });
                Record(requirement, "requirement", Outcome.SourceOnly, "requirement-trace", note: realizations.Count == 0 ? "no operation of a plan realizes it" : $"realized by {string.Join(", ", realizations.Select(realization => realization.Target))}");
            }
            foreach (var verification in elements.Where(element => element.Keyword == "verification"))
                Record(verification, "verification", Outcome.SourceOnly, "requirement-trace", note: "pending: only a run against a build gives a verdict");
            return [.. traces];
        }

        // The nearest package that holds an element.
        private static string? PackageOf(SysmlElement element)
        {
            var package = element.Owner;
            while (package != null && package.Keyword != "package") package = package.Owner;
            return package?.QualifiedName;
        }

        private static SysmlElement? Verification(SysmlElement verify)
        {
            for (var owner = verify.Owner; owner != null; owner = owner.Owner)
                if (owner.Keyword == "verification") return owner;
            return null;
        }

        // ---- Records ----

        private void Record(SysmlElement source, string role, Outcome outcome, string rule, string? unit = null, string? target = null, IReadOnlyList<SysmlElement>? path = null, string? note = null, string? binding = null)
        {
            if (target != null && source.Id == null && source.Name != null && nameBound.Add(source))
                diagnostics.Add(new("name-bound-identity", DiagnosticSeverity.Warning, $"{Shown(source)} has no persistent ID, so the UML elements derived from it follow its name: a rename removes them and adds others.")
                {
                    Location = source.NameSpan.ToString(), Plans = unit == null ? [] : [unit], Rule = Rules.Named(rule), Resolution = "Give it a Rac::Id."
                });
            correspondences.Add(new(source.Identity, role, outcome, Rules.Named(rule))
            {
                Path = [.. (path ?? []).Select(step => step.Identity)],
                Unit = unit,
                Target = target == null ? null : $"{files[unit!]}#{target}",
                Binding = binding,
                Location = source.NameSpan.ToString(),
                Note = note
            });
        }

        private void Block(SysmlElement source, string code, string message, string unit, string? resolution = null)
        {
            diagnostics.Add(new(code, DiagnosticSeverity.Error, message) { Location = source.NameSpan.ToString(), Plans = [unit], Resolution = resolution });
            correspondences.Add(new(source.Identity, "blocked", Outcome.Blocked, Rules.Named(code)) { Unit = unit, Location = source.NameSpan.ToString(), Note = message });
        }

        private static string Shown(SysmlElement element) => element.QualifiedName ?? element.Name ?? element.Identity;

        private static string Pascal(string name) => name.Length == 0 ? name : char.ToUpperInvariant(name[0]) + name[1..];
    }
}
