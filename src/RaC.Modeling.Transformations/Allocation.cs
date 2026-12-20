using RaC.Interchange.Sysml;

namespace RaC.Modeling.Transformations;

/// <summary>What the manifest says of a part usage of the system.</summary>
public enum Disposition
{
    /// <summary>The software of a plan.</summary>
    Software,
    /// <summary>Outside this workspace: another team's system, a device, a person.</summary>
    External,
    /// <summary>Left for later, on purpose.</summary>
    Deferred
}

/// <summary>An action of the system that a plan must realize, because the system allocates it to one of the plan's usages.</summary>
/// <param name="Action">The action usage.</param>
/// <param name="Usage">The part usage that it is allocated to.</param>
/// <param name="Flow">For an action that handles messages: the flow that delivers them. Null for an action that is called.</param>
public sealed record Obligation(SysmlElement Action, SysmlElement Usage, SysmlElement? Flow)
{
    /// <summary>The qualified ID of the RaC operation that the action binds, such as SAGA:OP-HANDLE, or null.</summary>
    public string? Operation => Action.MetadataValue(SysmlReader.CallMetadata, "operation")?.Text;
}

/// <summary>A plan of the manifest, with what the system gives it.</summary>
/// <param name="Usages">Its part usages, in the order of the manifest.</param>
/// <param name="Obligations">In the order of the model.</param>
/// <param name="Types">The definitions that only this plan uses, and so owns, in the order of the model.</param>
/// <param name="Imports">The shared packages that it imports, in the order of the manifest.</param>
public sealed record PlanUnit(SoftwarePlan Plan, IReadOnlyList<SysmlElement> Usages, IReadOnlyList<Obligation> Obligations, IReadOnlyList<SysmlElement> Types, IReadOnlyList<PackageUnit> Imports);

/// <summary>A shared package of the manifest, with the definitions that it owns.</summary>
/// <param name="Imports">The other shared packages that its definitions use.</param>
public sealed record PackageUnit(SharedPackage Package, IReadOnlyList<SysmlElement> Items)
{
    public IReadOnlyList<PackageUnit> Imports { get; internal set; } = [];
}

/// <summary>Something of the system that no plan takes, and why. Nothing is left out without one.</summary>
/// <param name="Element">The identity of the element.</param>
public sealed record Exclusion(string Element, string Reason);

/// <summary>
/// A flow of the system between two usages, checked: each end is a part usage, a port of its definition and a feature
/// of the port's definition.
/// </summary>
public sealed record SystemFlow(SysmlElement Flow, SysmlElement Payload, FlowEnd Source, FlowEnd Target);

/// <param name="Part">The part usage of the system.</param>
/// <param name="Port">The port usage of the part's definition.</param>
/// <param name="Feature">The directed feature of the port's definition.</param>
public sealed record FlowEnd(SysmlElement Part, SysmlElement Port, SysmlElement Feature);

/// <summary>
/// One system split into software: which usages are which plan, what each plan must realize, who owns each shared
/// definition and in which order the designs depend on each other. An error among the diagnostics blocks generation.
/// </summary>
public sealed class SystemAllocation
{
    internal SystemAllocation(SysmlModel model, PlanManifest manifest)
    {
        Model = model;
        Manifest = manifest;
    }

    public SysmlModel Model { get; }
    public PlanManifest Manifest { get; }
    public IReadOnlyList<PlanUnit> Plans { get; internal set; } = [];
    public IReadOnlyList<PackageUnit> Packages { get; internal set; } = [];

    /// <summary>What the manifest says of each part usage that it names.</summary>
    public IReadOnlyDictionary<SysmlElement, Disposition> Dispositions { get; internal set; } = new Dictionary<SysmlElement, Disposition>();

    /// <summary>The flows between the usages, in the order of the model.</summary>
    public IReadOnlyList<SystemFlow> Flows { get; internal set; } = [];

    /// <summary>The ID of the plan or of the shared package that owns each definition that software uses.</summary>
    public IReadOnlyDictionary<SysmlElement, string> Owners { get; internal set; } = new Dictionary<SysmlElement, string>();

    /// <summary>The IDs of the shared packages and of the plans, each after what it imports.</summary>
    public IReadOnlyList<string> BuildOrder { get; internal set; } = [];

    public IReadOnlyList<Exclusion> Exclusions { get; internal set; } = [];
    public IReadOnlyList<ModelDiagnostic> Diagnostics { get; internal set; } = [];

    public bool IsBlocked => Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>The plan that a part usage is the software of, or null.</summary>
    public PlanUnit? PlanOf(SysmlElement usage) => Plans.FirstOrDefault(plan => plan.Usages.Contains(usage));

    /// <summary>The feature of a port as the part sees it: in or out, reversed when the port is conjugated.</summary>
    public static string? Direction(SysmlElement port, SysmlElement feature) => (feature.Direction, port.IsConjugated) switch
    {
        ("in", true) => "out",
        ("out", true) => "in",
        var (direction, _) => direction
    };
}

/// <summary>Splits a system into the software of a manifest (M1 of PLAN.RAC.MODELING.md, §2).</summary>
public static class Allocator
{
    private static readonly string[] Shareable = ["item def", "attribute def", "enum def"];

    public static SystemAllocation Allocate(SysmlModel model, PlanManifest manifest) => new Run(model, manifest).Allocate();

    private sealed class Run(SysmlModel model, PlanManifest manifest)
    {
        private readonly List<ModelDiagnostic> diagnostics = [];
        private readonly List<Exclusion> exclusions = [];
        private readonly Dictionary<SysmlElement, Disposition> dispositions = [];
        private readonly Dictionary<SysmlElement, SoftwarePlan> planOf = [];
        private Dictionary<SysmlElement, int>? positions;

        public SystemAllocation Allocate()
        {
            // ---- What the manifest names ----
            foreach (var plan in manifest.Plans)
                foreach (var entry in plan.Usages)
                    if (Named(entry, "part", $"the usage of plan {plan.Id}") is { } usage && Dispose(usage, Disposition.Software, entry, plan.Id)) planOf[usage] = plan;
            foreach (var entry in manifest.External)
                if (Named(entry, "part", "an external usage") is { } usage) Dispose(usage, Disposition.External, entry, null);
            foreach (var entry in manifest.Deferred)
                if (Named(entry, "part", "a deferred usage") is { } usage) Dispose(usage, Disposition.Deferred, entry, null);

            var packageOf = new Dictionary<SysmlElement, SharedPackage>();
            var packages = new List<PackageUnit>();
            foreach (var package in manifest.Packages)
            {
                var items = new List<SysmlElement>();
                foreach (var entry in package.Items)
                {
                    if (Named(entry, Shareable, $"an item of package {package.Id}") is not { } item) continue;
                    if (packageOf.TryGetValue(item, out var other))
                        Error("competing-owners", $"{item.QualifiedName} is an item of both {other.Id} and {package.Id}. A shared definition has one owner.", entry.Location, [other.Id, package.Id],
                            "Keep it in one package.");
                    else
                    {
                        packageOf[item] = package;
                        items.Add(item);
                    }
                }
                packages.Add(new(package, [.. items.OrderBy(Position)]));
            }

            // ---- The system: what holds the usages of the plans ----
            var contexts = planOf.Keys.Select(usage => usage.Owner!).Distinct().ToArray();
            foreach (var context in contexts)
                foreach (var part in context.Members.Where(member => member.Keyword == "part" && !dispositions.ContainsKey(member)))
                    Error("no-disposition", $"{part.QualifiedName} is a part of the system, and the manifest says nothing of it.", part.NameSpan.ToString(), [],
                        $"Give {(part.Id == null ? "it a persistent ID, and give that" : $"'{part.Id}'")} to a plan, or list it under external or deferred in {manifest.Path}.");

            var flows = contexts.SelectMany(context => context.Members.Where(member => member.Keyword == "flow")).Select(Flow).OfType<SystemFlow>().ToArray();
            Providers(flows);
            var obligations = contexts.SelectMany(context => context.Members.Where(member => member.Keyword == "action")).Select(action => Responsibility(action, flows)).OfType<Obligation>().ToArray();

            // ---- Who owns each definition ----
            var uses = manifest.Plans.ToDictionary(plan => plan, plan => Closure(planOf.Where(pair => pair.Value == plan).Select(pair => pair.Key).SelectMany(usage => Used(usage, obligations))));
            var owners = packageOf.ToDictionary(pair => pair.Key, pair => pair.Value.Id);
            foreach (var definition in uses.Values.SelectMany(used => used).Distinct().Where(definition => !packageOf.ContainsKey(definition)).OrderBy(Position))
            {
                var users = manifest.Plans.Where(plan => uses[plan].Contains(definition)).ToArray();
                if (users.Length == 1) owners[definition] = users[0].Id;
                else Error("missing-owner", $"{definition.QualifiedName} is used by {string.Join(" and ", users.Select(plan => plan.Id))}, and no shared package owns it.",
                    definition.NameSpan.ToString(), [.. users.Select(plan => plan.Id)],
                    $"Add {(definition.Id == null ? "its persistent ID" : $"'{definition.Id}'")} to the items of a shared package in {manifest.Path}, and import that package in each plan.");
            }
            foreach (var unit in packages)
            {
                var imported = new List<PackageUnit>();
                foreach (var definition in Closure(unit.Items).Where(definition => !unit.Items.Contains(definition)).OrderBy(Position))
                {
                    if (packageOf.TryGetValue(definition, out var other)) imported.Add(packages.Single(candidate => candidate.Package == other));
                    else Error("missing-owner", $"{definition.QualifiedName} is used by the shared package {unit.Package.Id}, and no shared package owns it.", definition.NameSpan.ToString(), [unit.Package.Id],
                        $"Add {(definition.Id == null ? "its persistent ID" : $"'{definition.Id}'")} to the items of a shared package in {manifest.Path}: a shared package cannot depend on a plan.");
                }
                unit.Imports = [.. imported.Distinct()];
            }

            var plans = new List<PlanUnit>();
            foreach (var plan in manifest.Plans)
            {
                var imports = new List<PackageUnit>();
                foreach (var entry in plan.Imports)
                {
                    if (packages.FirstOrDefault(unit => unit.Package.Id == entry.Id) is { } import) imports.Add(import);
                    else Error("manifest", $"Plan {plan.Id} imports '{entry.Id}', which is not a shared package of the manifest.", entry.Location, [plan.Id]);
                }
                foreach (var needed in uses[plan].Where(packageOf.ContainsKey).GroupBy(definition => packageOf[definition]).Where(needed => imports.All(import => import.Package != needed.Key)))
                    Error("missing-import", $"Plan {plan.Id} uses {string.Join(", ", needed.Select(definition => definition.Name))} of the shared package {needed.Key.Id}, which it does not import.",
                        plan.Location, [plan.Id, needed.Key.Id], $"Add {needed.Key.Id} to the imports of {plan.Id}.");
                foreach (var unused in imports.Where(import => !uses[plan].Any(definition => packageOf.GetValueOrDefault(definition) == import.Package)))
                    diagnostics.Add(new("unused-import", DiagnosticSeverity.Warning, $"Plan {plan.Id} imports {unused.Package.Id} and uses nothing of it.") { Location = plan.Location, Plans = [plan.Id] });
                var usages = plan.Usages.Select(entry => model.Ids.GetValueOrDefault(entry.Id)).OfType<SysmlElement>().Where(usage => planOf.GetValueOrDefault(usage) == plan).ToArray();
                plans.Add(new(plan, usages, [.. obligations.Where(obligation => usages.Contains(obligation.Usage))],
                    [.. owners.Where(pair => pair.Value == plan.Id && !packageOf.ContainsKey(pair.Key)).Select(pair => pair.Key).OrderBy(Position)], imports));
            }

            return new(model, manifest)
            {
                Plans = plans,
                Packages = packages,
                Dispositions = dispositions,
                Flows = flows,
                Owners = owners,
                BuildOrder = Order(plans, packages),
                Exclusions = exclusions,
                Diagnostics = diagnostics
            };
        }

        // ---- The manifest and the model ----

        private SysmlElement? Named(ManifestEntry entry, string keyword, string what) => Named(entry, [keyword], what);

        private SysmlElement? Named(ManifestEntry entry, string[] keywords, string what)
        {
            if (!model.Ids.TryGetValue(entry.Id, out var element))
            {
                // A name is a hint, never an identity: the manifest names persistent IDs only.
                var hint = model.Elements().Where(candidate => candidate.Name == entry.Id || candidate.QualifiedName == entry.Id).OrderBy(candidate => keywords.Contains(candidate.Keyword) ? 0 : 1).FirstOrDefault();
                Error("manifest-unknown-id", $"'{entry.Id}', {what}, is not the persistent ID of an element of the system.", entry.Location, [],
                    hint == null ? "Give the element a Rac::Id with this ID, or correct the manifest." : $"{hint.QualifiedName} has this name: give it a Rac::Id, and name that ID here.");
                return null;
            }
            if (keywords.Contains(element.Keyword) && !element.IsLibrary) return element;
            Error("manifest-wrong-kind", $"'{entry.Id}', {what}, is {element.QualifiedName}, a {element.Keyword}{(element.IsLibrary ? " of a library" : "")}. A {string.Join(" or a ", keywords)} of the system is expected.", entry.Location, []);
            return null;
        }

        private bool Dispose(SysmlElement usage, Disposition disposition, ManifestEntry entry, string? plan)
        {
            if (dispositions.TryAdd(usage, disposition)) return true;
            var other = planOf.GetValueOrDefault(usage)?.Id;
            Error("competing-owners", $"{usage.QualifiedName} is {Shown(dispositions[usage], other)} and {Shown(disposition, plan)}. A usage is one or the other.", entry.Location,
                [.. new[] { other, plan }.OfType<string>().Distinct()], "Keep one of them in the manifest.");
            return false;
        }

        private static string Shown(Disposition disposition, string? plan) => disposition == Disposition.Software ? $"the software of plan {plan}" : disposition.ToString().ToLowerInvariant();

        // ---- Flows ----

        private SystemFlow? Flow(SysmlElement flow)
        {
            if (flow.Source == null || flow.Target == null) return null;
            const string rule = "flow-ends";
            FlowEnd? End(SysmlPath path, string side)
            {
                if (path.Steps is [{ Keyword: "part" } part, { Keyword: "port" } port, { Direction: not null } feature]) return new(part, port, feature);
                Error("flow-shape", $"The flow {Shown(flow)} {side} {path}, which is not a directed feature of a port of a part of the system.", path.Span.ToString(), [],
                    "Write it as part.port.feature, where the feature is declared in or out in the port's definition.", rule);
                return null;
            }
            if (End(flow.Source, "starts from") is not { } source || End(flow.Target, "ends at") is not { } target) return null;
            var plans = new[] { source.Part, target.Part }.Select(part => planOf.GetValueOrDefault(part)?.Id).OfType<string>().Distinct().ToArray();
            var sound = true;
            void Refuse(string code, string message, SourceSpan span, string resolution)
            {
                Error(code, message, span.ToString(), plans, resolution, rule);
                sound = false;
            }
            if (SystemAllocation.Direction(source.Port, source.Feature) != "out")
                Refuse("flow-direction", $"The flow {Shown(flow)} starts from {flow.Source}, which {source.Part.Name} receives: it is '{SystemAllocation.Direction(source.Port, source.Feature)}' there.", flow.Source.Span,
                    "A flow starts from a feature that its part sends: swap the ends, or conjugate the port with ~.");
            if (SystemAllocation.Direction(target.Port, target.Feature) != "in")
                Refuse("flow-direction", $"The flow {Shown(flow)} ends at {flow.Target}, which {target.Part.Name} sends: it is '{SystemAllocation.Direction(target.Port, target.Feature)}' there.", flow.Target.Span,
                    "A flow ends at a feature that its part receives: swap the ends, or conjugate the port with ~.");
            var payload = flow.Payload ?? source.Feature.Type;
            if (payload == null || source.Feature.Type == null || target.Feature.Type == null)
            {
                Refuse("flow-type", $"The flow {Shown(flow)} carries nothing that has a type.", flow.NameSpan, "Give a type to the features at both ends.");
                return null;
            }
            if (!source.Feature.Type.ConformsTo(payload))
                Refuse("flow-type", $"The flow {Shown(flow)} carries {payload.QualifiedName}, but {flow.Source} sends {source.Feature.Type.QualifiedName}.", flow.Source.Span, "Both must be the same definition, or what is sent must specialize what the flow carries.");
            if (!payload.ConformsTo(target.Feature.Type))
                Refuse("flow-type", $"The flow {Shown(flow)} carries {payload.QualifiedName}, but {flow.Target} receives {target.Feature.Type.QualifiedName}.", flow.Target.Span, "Both must be the same definition, or what the flow carries must specialize what is received.");
            var (sent, received) = (source.Feature.Multiplicity, target.Feature.Multiplicity);
            if (sent.Lower < received.Lower || (received.Upper != null && (sent.Upper == null || sent.Upper > received.Upper)))
                Refuse("flow-multiplicity", $"The flow {Shown(flow)} sends {sent} of {payload.Name}, and {flow.Target} receives {received}.", flow.Target.Span, "What is sent must fit in what is received.");
            return sound ? new(flow, payload, source, target) : null;
        }

        // Each message that software waits for needs one sender, in the system or declared outside it.
        private void Providers(SystemFlow[] flows)
        {
            foreach (var (usage, plan) in planOf)
                foreach (var port in usage.Type?.Features().Where(feature => feature.Keyword == "port") ?? [])
                    foreach (var feature in port.Type?.Features().Where(feature => feature.Direction != null) ?? [])
                    {
                        var connected = flows.Where(flow => flow.Source.Part == usage && flow.Source.Port == port && flow.Source.Feature == feature
                            || flow.Target.Part == usage && flow.Target.Port == port && flow.Target.Feature == feature).ToArray();
                        var where = $"{usage.Name}.{port.Name}.{feature.Name}";
                        if (SystemAllocation.Direction(port, feature) == "in" && connected.Length == 0)
                            Error("missing-provider", $"Nothing sends {feature.Type?.Name} to {where}: plan {plan.Id} waits for a message that no part provides.", usage.NameSpan.ToString(), [plan.Id],
                                "Add a flow that ends there. Its source may be a part that the manifest lists as external.", "flow-ends");
                        else if (SystemAllocation.Direction(port, feature) == "in" && connected.Length > 1)
                            Error("multiple-providers", $"{connected.Length} flows end at {where}: {string.Join(", ", connected.Select(flow => Shown(flow.Flow)))}. RaC has no policy yet for a message with several senders.",
                                connected[1].Flow.NameSpan.ToString(), [plan.Id], "Give each sender its own port, or its own feature.", "flow-ends");
                        else if (connected.Length == 0)
                            diagnostics.Add(new("unconsumed-output", DiagnosticSeverity.Warning, $"No flow starts from {where}: plan {plan.Id} sends a message that nothing receives.")
                                { Location = usage.NameSpan.ToString(), Plans = [plan.Id], Rule = Rules.Named("flow-ends") });
                    }
        }

        // ---- Responsibilities ----

        private Obligation? Responsibility(SysmlElement action, SystemFlow[] flows)
        {
            const string rule = "allocated-action";
            var allocations = action.Owner!.Members.Where(member => member.Keyword == "allocate" && member.Source?.Last == action && member.Target != null).ToArray();
            if (allocations.Length == 0)
            {
                Error("unallocated", $"The action {action.QualifiedName} is allocated to no part, so nothing is responsible for it.", action.NameSpan.ToString(), [],
                    $"Add 'allocate {action.Name} to <part>;' next to it.", rule);
                return null;
            }
            var targets = allocations.Select(allocation => allocation.Target!.Steps[0]).Distinct().ToArray();
            if (targets.Length > 1)
            {
                Error("competing-owners", $"The action {action.QualifiedName} is allocated to {string.Join(" and ", targets.Select(target => target.Name))}. RaC has no policy yet for a responsibility with several realizations.",
                    allocations[1].NameSpan.ToString(), [.. targets.Select(target => planOf.GetValueOrDefault(target)?.Id).OfType<string>().Distinct()], "Allocate it to one part.", rule);
                return null;
            }
            var usage = targets[0];
            if (!dispositions.TryGetValue(usage, out var disposition))
            {
                // A part of the system without a disposition is already reported; anything else cannot be given one.
                if (usage.Keyword != "part" || usage.Owner != action.Owner)
                    Error("allocation-target", $"The action {action.QualifiedName} is allocated to {allocations[0].Target}, which is not a part of {action.Owner.QualifiedName}.", allocations[0].Target!.Span.ToString(), [],
                        "Allocate it to a part of the system that holds it.", rule);
                return null;
            }
            if (disposition != Disposition.Software)
            {
                exclusions.Add(new(action.Identity, $"allocated to {usage.Identity}, which is {disposition.ToString().ToLowerInvariant()}"));
                return null;
            }
            var plan = planOf[usage].Id;
            var (call, message) = (action.HasMetadata(SysmlReader.CallMetadata), action.HasMetadata(SysmlReader.MessageMetadata));
            if (call == message)
            {
                Error("no-binding", call ? $"The action {action.QualifiedName} is both called and the handler of a message." : $"The action {action.QualifiedName} is allocated to software, and the model does not say how software realizes it.",
                    action.NameSpan.ToString(), [plan], "Annotate it with @Rac::Call for an operation that a caller waits for, or with @Rac::Message { flowId = \"...\"; } for the handler of a flow.", rule);
                return null;
            }
            if (call) return new(action, usage, null);

            var id = action.MetadataValue(SysmlReader.MessageMetadata, "flowId");
            if (id == null) return null;
            var named = model.Ids.GetValueOrDefault(id.Text);
            if (named?.Keyword != "flow")
            {
                Error("binding-mismatch", $"The action {action.QualifiedName} handles the flow '{id.Text}', which is {(named == null ? "not a persistent ID of the system" : $"{named.QualifiedName}, a {named.Keyword}")}.", id.Span.ToString(), [plan],
                    "Give the persistent ID of a flow.", rule);
                return null;
            }
            if (flows.FirstOrDefault(candidate => candidate.Flow == named) is not { } flow) return null;
            if (flow.Target.Part != usage)
            {
                Error("binding-mismatch", $"The action {action.QualifiedName} is allocated to {usage.Name}, but the flow {Shown(named)} that it handles ends at {flow.Target.Part.Name}.", id.Span.ToString(), [plan],
                    "A handler belongs to the part that receives the message.", rule);
                return null;
            }
            var inputs = action.Features().Where(feature => feature.Direction != null).ToArray();
            if (inputs is not [{ Direction: "in", Type: { } type }] || !flow.Payload.ConformsTo(type))
            {
                Error("binding-mismatch", $"The action {action.QualifiedName} handles the flow {Shown(named)}, so it takes one input of {flow.Payload.QualifiedName} and gives no output: it has ({string.Join(", ", inputs.Select(feature => $"{feature.Direction} {feature.Name} : {feature.Type?.Name}"))}).",
                    action.NameSpan.ToString(), [plan], "A handler answers with another flow, not with an output.", rule);
                return null;
            }
            return new(action, usage, named);
        }

        // ---- Definitions that software uses ----

        // What a usage mentions: the types of its attributes, of the messages of its ports, and of the parameters of its obligations.
        private static IEnumerable<SysmlElement> Used(SysmlElement usage, Obligation[] obligations)
        {
            var features = usage.Type?.Features() ?? [];
            return features.Where(feature => feature.Keyword == "attribute").Select(feature => feature.Type)
                .Concat(features.Where(feature => feature.Keyword == "port").SelectMany(port => port.Type?.Features().Where(feature => feature.Direction != null).Select(feature => feature.Type) ?? []))
                .Concat(obligations.Where(obligation => obligation.Usage == usage).SelectMany(obligation => obligation.Action.Features().Where(feature => feature.Direction != null).Select(feature => feature.Type)))
                .OfType<SysmlElement>();
        }

        // The definitions, with those that their attributes and their generals mention, without those of a library.
        private static HashSet<SysmlElement> Closure(IEnumerable<SysmlElement> definitions)
        {
            var all = new HashSet<SysmlElement>();
            void Visit(SysmlElement definition)
            {
                if (definition.IsLibrary || !Shareable.Contains(definition.Keyword) || !all.Add(definition)) return;
                foreach (var general in definition.Specializes) Visit(general);
                foreach (var type in definition.Members.Where(member => member.Keyword is "attribute" or "item").Select(member => member.Type).OfType<SysmlElement>()) Visit(type);
            }
            foreach (var definition in definitions) Visit(definition);
            return all;
        }

        // ---- Build order ----

        // Each unit after what it imports. A cycle is reported with its path, and what is in it comes last.
        private IReadOnlyList<string> Order(List<PlanUnit> plans, List<PackageUnit> packages)
        {
            var imports = packages.ToDictionary(unit => unit.Package.Id, unit => unit.Imports.Select(import => import.Package.Id).ToArray(), StringComparer.Ordinal);
            foreach (var plan in plans) imports[plan.Plan.Id] = [.. plan.Imports.Select(import => import.Package.Id)];
            var order = new List<string>();
            var visiting = new List<string>();
            var reported = false;
            void Visit(string id)
            {
                if (order.Contains(id)) return;
                var at = visiting.IndexOf(id);
                if (at >= 0)
                {
                    if (!reported)
                        Error("build-cycle", $"The shared packages import each other in a circle: {string.Join(" -> ", visiting.Skip(at).Append(id))}. No order builds them.",
                            packages.First(unit => unit.Package.Id == id).Package.Location, [.. visiting.Skip(at)], "Move the definitions that both need into one package, or into a third one.");
                    reported = true;
                    return;
                }
                visiting.Add(id);
                foreach (var import in imports[id].Order(StringComparer.Ordinal)) Visit(import);
                visiting.Remove(id);
                order.Add(id);
            }
            foreach (var id in imports.Keys.Order(StringComparer.Ordinal)) Visit(id);
            return order;
        }

        // ---- Reporting ----

        private static string Shown(SysmlElement element) => element.Name ?? element.Id ?? $"at {element.NameSpan}";

        private int Position(SysmlElement element) => (positions ??= model.Elements().Select((each, index) => (each, index)).ToDictionary(pair => pair.each, pair => pair.index)).GetValueOrDefault(element, int.MaxValue);

        private void Error(string code, string message, string location, IReadOnlyList<string> plans, string? resolution = null, string? rule = null) =>
            diagnostics.Add(new(code, DiagnosticSeverity.Error, message) { Location = location, Plans = plans, Resolution = resolution, Rule = rule == null ? null : Rules.Named(rule) });
    }
}
