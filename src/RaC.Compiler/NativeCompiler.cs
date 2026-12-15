using System.Linq.Expressions;
using System.Reflection;
using RaC.Graph;
using RaC.Sdk;

namespace RaC.Compiler;

// Trusted native assemblies supply the declarations. Roslyn supplies exact source identities.
public sealed class NativeCompiler
{
    public TraceGraph Graph { get; } = new();
    public Dictionary<Type, string> Ids { get; } = [];
    public Dictionary<MemberInfo, string> Symbols { get; } = [];
    public Dictionary<string, Type> Types { get; } = [];
    public IReadOnlyList<Specification> Specs { get; }

    private static readonly Dictionary<Type, string> Relations = new()
    {
        [typeof(ISatisfies<>)] = "satisfies", [typeof(IVerifies<>)] = "verifies",
        [typeof(IRequires<>)] = "requires", [typeof(IRequiresRequirement<>)] = "requires",
        [typeof(IRefines<>)] = "refines", [typeof(IDerivedFrom<>)] = "derivedFrom",
        [typeof(IPartOf<>)] = "partOf", [typeof(IAddresses<>)] = "addresses",
        [typeof(IDependsOn<>)] = "dependsOn", [typeof(IExcludes<>)] = "excludes",
        [typeof(IConflictsWith<>)] = "conflictsWith", [typeof(ISupersedes<>)] = "supersedes",
        [typeof(IConstrains<>)] = "constrains", [typeof(IControlledBy<>)] = "controlledBy",
        [typeof(IWhenEnabled<>)] = "whenEnabled", [typeof(IWhenDisabled<>)] = "whenDisabled"
    };

    public NativeCompiler(params Specification[] specs)
    {
        Specs = specs;
        foreach (var spec in specs) Declare(spec);
        foreach (var spec in specs) Connect(spec);
        Graph.Validate();
    }

    private void Declare(Specification spec)
    {
        var root = spec.GetType();
        var prefix = RacId.Format(root);
        void Register(Type type, string kind, string id)
        {
            Graph.Add(new(id, kind, type.Name.Split('`')[0]));
            Ids.Add(type, id);
            Types.Add(id, type);
            Symbols.Add(type, id);
            if (type != root) Graph.Link(prefix, "contains", id);
        }
        Register(root, "spec", prefix);
        Register(spec.Subject, "product", $"{prefix}:PRODUCT");
        foreach (var t in root.Assembly.GetExportedTypes().Where(t => t.Namespace == root.Namespace && !t.IsAbstract))
        {
            if (t.IsSubclassOf(typeof(Criterion)))
            {
                var id = t.GetCustomAttribute<IdAttribute>()?.Value ??
                    throw new InvalidDataException($"Missing criterion identity on {t}");
                Register(t, "test", $"{prefix}:TEST:{RacId.Format(id)}");
                if (id.Namespace != root.Namespace || id.Assembly != root.Assembly)
                    throw new InvalidDataException($"Foreign acceptance identity on {t}");
                continue;
            }
            if (t.IsSubclassOf(typeof(Toggle))) Register(t, "toggle", $"{prefix}:TOGGLE:{t.Name}");
            else if (t != root && typeof(IRacId).IsAssignableFrom(t))
            {
                var kind = t.IsSubclassOf(typeof(Requirement)) ? "requirement"
                    : t.IsSubclassOf(typeof(Feature)) ? "feature"
                    : t.IsSubclassOf(typeof(AcceptanceId)) ? "criterion"
                    : t.IsSubclassOf(typeof(Risk)) ? "risk"
                    : t.IsSubclassOf(typeof(Record)) ? "artefact" : "precondition";
                Register(t, kind, $"{prefix}:{RacId.Format(t)}");
            }
        }
        foreach (var operation in spec.Operations)
        {
            var id = $"{prefix}:{operation.Id}";
            Graph.Add(new(id, "operation", operation.Method.Name));
            Symbols.Add(operation.Method, id);
            Graph.Link(id, "declaredOn", Ids[spec.Subject]);
            foreach (var feature in operation.Features) Graph.Link(Ids[feature], "boundTo", id);
            foreach (var pre in operation.Preconditions) Graph.Link(id, "assumes", Ids[pre.GetType()]);
        }
    }

    private void Connect(Specification spec)
    {
        var root = spec.GetType();
        foreach (var t in root.Assembly.GetExportedTypes().Where(t => t.Namespace == root.Namespace && Ids.ContainsKey(t)))
        {
            var id = Ids[t];
            if (t.IsSubclassOf(typeof(Criterion)))
            {
                var ac = Ids[t.GetCustomAttribute<IdAttribute>()!.Value];
                Graph.Link(id, "checks", ac);
                id = ac;
                var parent = t.BaseType!;
                while (!parent.IsGenericType || parent.GetGenericTypeDefinition() != typeof(Criterion<>))
                    parent = parent.BaseType!;
                Graph.Link(id, "belongsTo", Ids[parent.GenericTypeArguments[0]]);
                if (typeof(ILatencyBinding).IsAssignableFrom(t))
                    Graph.Link(id, "exercises", Ids[((ILatencyBinding)Activator.CreateInstance(t)!).ProcessType]);
            }
            foreach (var contract in t.GetInterfaces().Where(i => i.IsGenericType))
                if (Relations.TryGetValue(contract.GetGenericTypeDefinition(), out var relation))
                    Graph.Link(id, relation, Ids[contract.GenericTypeArguments.Single()]);
            if (t.IsSubclassOf(typeof(Requirement)))
                foreach (var toggle in ((Requirement)Activator.CreateInstance(t)!).Applicability.Switches)
                    Graph.Link(id, toggle.Value ? "whenEnabled" : "whenDisabled", Ids[toggle.Key]);
            if (t.IsSubclassOf(typeof(Toggle)) &&
                t.GetProperty("Read")?.GetValue(Activator.CreateInstance(t)) is LambdaExpression { Body: MemberExpression read })
            {
                var context = read.Member.DeclaringType!;
                var contextId = $"{Ids[root]}:CONTEXT:{context.Name}";
                if (Symbols.TryAdd(context, contextId)) Graph.Add(new(contextId, "context", context.Name));
                var memberId = $"{contextId}.{read.Member.Name}";
                if (Symbols.TryAdd(read.Member, memberId)) Graph.Add(new(memberId, "property", read.Member.Name));
                Graph.Link(memberId, "declaredOn", contextId);
                Graph.Link(id, "reads", memberId);
            }
        }
    }

    public IEnumerable<Type> Targets(Type node, string relation) =>
        Graph.Out(Ids[node]).Where(edge => edge.Relation == relation).Select(edge => Types[edge.To]);

    public void RegisterTest(MethodInfo method)
    {
        var criterion = method.GetCustomAttribute<IdAttribute>()?.Value;
        if (criterion == null || !Ids.TryGetValue(criterion, out var ac) || Graph[ac].Kind != "criterion")
            throw new InvalidDataException($"Missing or unknown acceptance criterion on {method}");
        var root = Graph.In(ac).Single(edge => edge.Relation == "contains").From;
        var id = $"{root}:TEST:{method.Module.Assembly.GetName().Name}:{method.DeclaringType!.FullName}.{method.Name}";
        Graph.Add(new(id, "test", method.Name));
        Symbols.Add(method, id);
        Graph.Link(root, "contains", id);
        Graph.Link(id, "checks", ac);
    }

    public void Observe(Type test, Type concrete, ExecutionScope scope, string status, string? reason, Guid build)
        => Observe(test, concrete.GenericTypeArguments.Select(t => t.FullName!).ToArray(), scope, status, reason, build);

    public void Observe(MethodInfo test, ExecutionScope scope, string status, string? reason, Guid build, TestScores? scores = null)
        => Observe(test, [], scope, status, reason, build, scores);

    private void Observe(MemberInfo test, string[] arguments, ExecutionScope scope, string status, string? reason, Guid build, TestScores? scores = null)
    {
        var testId = Symbols[test];
        var switches = scope.Switches.ToDictionary(pair => Ids[pair.Key], pair => pair.Value);
        var id = $"{testId}:{scope.Target}:{scope.Configuration}:{scope.Environment}[{string.Join(",", arguments)}]";
        Graph.Add(new(id, "evidence", Graph[testId].Name,
            new(scope.Configuration, scope.Environment, arguments, switches, status, reason, build, scores)));
        Graph.Link(id, "resultOf", testId);
    }
}
