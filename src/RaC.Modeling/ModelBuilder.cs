using RaC.Compiler;
using RaC.Scaffold.Model;
using RaC.Sdk;
using RaC.Templates.CSharp;

namespace RaC.Modeling;

/// <summary>
/// Turns a specification into the models that template packs and transformers read. Constructors and metadata of the
/// specification run, so it must be trusted. No check and no operation of the product runs.
/// </summary>
public static class ModelBuilder
{
    private static readonly (Type Base, CriterionKind Kind)[] Kinds =
    [
        (typeof(Contract<>), CriterionKind.Contract), (typeof(Invariant<>), CriterionKind.Invariant),
        (typeof(Scenario<>), CriterionKind.Scenario), (typeof(Process<>), CriterionKind.Process),
        (typeof(Measure<>), CriterionKind.Measure), (typeof(PlannedCheck<>), CriterionKind.Planned)
    ];

    /// <summary>The criteria of a specification, with the product that it describes.</summary>
    /// <exception cref="InvalidDataException">The specification is not consistent, or its product cannot be modelled.</exception>
    public static ScaffoldModel Model(Specification specification) => Criteria(specification) with { Product = Product(specification) };

    /// <summary>The criteria of a specification, in the order of their IDs.</summary>
    /// <exception cref="InvalidDataException">The specification is not consistent.</exception>
    public static ScaffoldModel Criteria(Specification specification)
    {
        var compiler = new NativeCompiler(specification);
        var root = compiler.Ids[specification.GetType()];
        return new(root, [.. compiler.Graph.Nodes.Where(node => node.Kind == "criterion").OrderBy(node => node.Id, StringComparer.Ordinal)
            .Select(node => Criterion(compiler, root, node.Id))]);
    }

    /// <summary>The structure of the C# product that a specification describes.</summary>
    /// <exception cref="InvalidDataException">The product has something that the neutral model cannot express.</exception>
    public static ProductModel Product(Specification specification)
    {
        var root = RacId.Format(specification.GetType());
        return CSharpTransformer.Read(specification.Subject, specification.Operations.ToDictionary(operation => operation.Method, operation => $"{root}:{operation.Id}"),
            Names(specification));
    }

    /// <summary>The neutral names of a specification, by the type or the method that they name.</summary>
    /// <exception cref="InvalidDataException">The specification gives one member two names.</exception>
    public static IReadOnlyDictionary<System.Reflection.MemberInfo, string> Names(Specification specification)
    {
        var names = new Dictionary<System.Reflection.MemberInfo, string>();
        foreach (var name in specification.Names)
            if (!names.TryAdd(name.Member, name.Name) && names[name.Member] != name.Name)
                throw new InvalidDataException($"{name.Member} is named both {names[name.Member]} and {name.Name}.");
        return names;
    }

    private static AcceptanceCriterion Criterion(NativeCompiler compiler, string root, string id)
    {
        string Local(string qualified) => qualified[(root.Length + 1)..];
        var description = (AcceptanceId)Activator.CreateInstance(compiler.Types[id])!;
        var checks = compiler.Graph.In(id).Where(edge => edge.Relation == "checks").Select(edge => compiler.Types[edge.From]).ToArray();
        if (checks.Length > 1) throw new InvalidDataException($"{id} has {checks.Length} checks: {string.Join(", ", checks.Select(check => check.Name))}.");
        var check = checks.SingleOrDefault();
        return new(Local(id), description.How)
        {
            Kind = check == null ? CriterionKind.Planned : Kind(check),
            Feature = compiler.Targets(compiler.Types[id], "belongsTo").Select(feature => Local(compiler.Ids[feature])).SingleOrDefault(),
            Missing = check == null ? $"A check with [Id(typeof({compiler.Types[id].Name}))]" : Missing(check),
            Guards = [.. Guards(compiler, id, "whenEnabled", true), .. Guards(compiler, id, "whenDisabled", false)]
        };
    }

    private static CriterionKind Kind(Type check)
    {
        for (var type = check.BaseType; type != null; type = type.BaseType)
            foreach (var (known, kind) in Kinds)
                if (type.IsGenericType && type.GetGenericTypeDefinition() == known) return kind;
        return CriterionKind.Native;
    }

    private static string? Missing(Type check)
    {
        if (typeof(PlannedCheckInfo).IsAssignableFrom(check)) return ((PlannedCheckInfo)Activator.CreateInstance(check)!).MissingCapability;
        if (!typeof(ILatencyBinding).IsAssignableFrom(check)) return null;
        var requirement = (LatencyRequirement)Activator.CreateInstance(((ILatencyBinding)Activator.CreateInstance(check)!).RequirementType)!;
        return $"Latency measurements in the {requirement.Environment.Name} environment";
    }

    private static IEnumerable<ToggleGuard> Guards(NativeCompiler compiler, string id, string relation, bool enabled) =>
        compiler.Targets(compiler.Types[id], relation).Select(toggle => new ToggleGuard(((Toggle)Activator.CreateInstance(toggle)!).Key, enabled))
            .OrderBy(guard => guard.Key, StringComparer.Ordinal);
}
