namespace RaC.Sdk;

public readonly record struct Percentile
{
    public int Value { get; }
    public Percentile(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100);
        Value = value;
    }
    public static Percentile P99 => new(99);
}

public readonly record struct Measurement(int Samples, int Warmup, int Runs);
public sealed record EnvironmentProfile(string Name);

public sealed record MeasurementWindow(Type Start, int Attempt, Type End)
{
    public static MeasurementWindow Between<TEvent, TStart, TEnd>(int attempt)
        where TStart : TEvent where TEnd : TEvent => new(typeof(TStart), attempt, typeof(TEnd));
}

public abstract class Measure<F> : Criterion<F> where F : Feature;

public interface ILatencyBinding
{
    Type RequirementType { get; }
    Type ProcessType { get; }
    MeasurementWindow Window { get; }
}

public abstract class LatencyMeasure<F, R, P> : Measure<F>, IVerifies<R>, ILatencyBinding
    where F : Feature where R : LatencyRequirement where P : Process<F>
{
    public Type RequirementType => typeof(R);
    public Type ProcessType => typeof(P);
    public abstract MeasurementWindow Window { get; }
}

public abstract class Obligation(Type requirement, ExecutionScope scope)
{
    public Type Requirement { get; } = requirement;
    public ExecutionScope Scope { get; } = scope;
}

public sealed class LatencyObligation : Obligation
{
    public Type? Criterion { get; }
    public Type? Process { get; }
    public MeasurementWindow? Window { get; }
    public Measurement Measurement { get; }
    public Percentile Percentile { get; }
    public TimeSpan MaximumLatency { get; }
    public TimeSpan? Goal { get; }
    public EnvironmentProfile Environment { get; }
    public bool IsBound => Criterion is not null;
    public bool MatchesEnvironment => Environment.Name == Scope.Environment;

    internal LatencyObligation(LatencyRequirement requirement, ExecutionScope scope, ILatencyBinding? binding)
        : base(requirement.GetType(), scope)
    {
        Criterion = binding?.GetType();
        Process = binding?.ProcessType;
        Window = binding?.Window;
        Measurement = requirement.Measurement;
        Percentile = requirement.Percentile;
        MaximumLatency = requirement.MaximumLatency;
        Goal = requirement.Goal;
        Environment = requirement.Environment;
        if (Measurement.Samples <= 0 || Measurement.Runs <= 0 || Measurement.Warmup < 0 ||
            Percentile.Value == 0 || MaximumLatency <= TimeSpan.Zero ||
            Goal <= TimeSpan.Zero || Goal > MaximumLatency || string.IsNullOrWhiteSpace(Environment.Name))
            throw new InvalidOperationException($"Invalid latency budget for {requirement.Id}");
        if (binding is not null && (Window is null || Window.Attempt <= 0 || Window.Start == Window.End))
            throw new InvalidOperationException("A measurement needs two events and a positive attempt.");
    }
}

public static class LatencyPlanner
{
    // The native runner reads trusted specification properties. Portable lowering will use neutral IR.
    public static IEnumerable<LatencyObligation> Plan(LatencyRequirement requirement,
        IEnumerable<ExecutionScope> scopes, IEnumerable<ILatencyBinding> bindings)
    {
        var candidates = bindings.Where(b => b.RequirementType == requirement.GetType()).ToArray();
        foreach (var scope in scopes)
        {
            if (!requirement.Applicability.AppliesTo(scope)) continue;
            var applicable = candidates.Where(b => Matches(b.GetType(), scope) && Matches(b.ProcessType, scope));
            var binding = applicable.SingleOrDefault();
            // The requirement creates the obligation even when its witness is missing.
            yield return new LatencyObligation(requirement, scope, binding);
        }
    }

    private static bool Matches(Type type, ExecutionScope scope)
    {
        foreach (var edge in type.GetInterfaces().Where(t => t.IsGenericType))
        {
            var definition = edge.GetGenericTypeDefinition();
            if (definition != typeof(IWhenEnabled<>) && definition != typeof(IWhenDisabled<>)) continue;
            if (scope.Switches[edge.GenericTypeArguments[0]] != (definition == typeof(IWhenEnabled<>)))
                return false;
        }
        return true;
    }
}
