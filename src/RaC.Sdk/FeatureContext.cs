using System.Collections.Immutable;
using System.Linq.Expressions;

namespace RaC.Sdk;

// The product owns TContext. Only the specification references this binding.
public abstract class Toggle<TContext> : Toggle
{
    public abstract Expression<Func<TContext, bool>> Read { get; }
    public bool Matches(TContext context, ExecutionScope scope) =>
        Read.Compile()(context) == scope.Switches[GetType()];
}

public static class FeatureContext
{
    public static IEnumerable<Type> Links(Type node, Type relation) =>
        node.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == relation)
            .Select(i => i.GenericTypeArguments.Single());

    public static ExecutionScope Create(string configuration, string environment, DateOnly date,
        params (Toggle Toggle, bool? Enabled)[] settings) =>
        new("csharp", configuration, environment, date, settings.ToImmutableDictionary(
            s => s.Toggle.GetType(), s => s.Enabled ?? s.Toggle.Default));

    public static bool Enabled(Type feature, ExecutionScope scope) =>
        Links(feature, typeof(IControlledBy<>)).All(t => scope.Switches[t]);

    public static void Validate(IEnumerable<Type> features, ExecutionScope scope)
    {
        foreach (var feature in features.Where(f => Enabled(f, scope)))
        {
            foreach (var dependency in Links(feature, typeof(IRequires<>)))
                if (!Enabled(dependency, scope))
                    throw new InvalidOperationException($"{feature.Name} requires {dependency.Name}");
            foreach (var excluded in Links(feature, typeof(IExcludes<>)))
                if (Enabled(excluded, scope))
                    throw new InvalidOperationException($"{feature.Name} excludes {excluded.Name}");
        }
    }

    public static bool Matches(Type test, ExecutionScope scope) =>
        Links(test, typeof(IWhenEnabled<>)).All(t => scope.Switches[t]) &&
        Links(test, typeof(IWhenDisabled<>)).All(t => !scope.Switches[t]);
}

public enum RecoveryPoint { AfterCommitBeforeAcknowledgement, AfterDispatchBeforeCheckpoint }
public sealed record RecoveryPlan(RecoveryPoint Failure, int Redeliveries, int ExpectedCommittedEffects);
public abstract class RecoveryRequirement : ReliabilityRequirement
{
    public abstract RecoveryPlan Recovery { get; }
    public sealed override VerificationStrategy Verification => RaC.Sdk.Verification.Recovery;
}

public sealed record OraclePlan(string InputFormat, string ExpectedObservation, bool IndependentOfProduct);
public abstract class PortableOracleRequirement : Requirement
{
    public sealed override Kind Kind => Kind.Constraint;
    public abstract OraclePlan Oracle { get; }
    public sealed override VerificationStrategy Verification => RaC.Sdk.Verification.PortableOracle;
}

// Explicit integration obligations have no native pass path.
public interface PlannedCheckInfo { string MissingCapability { get; } }
public abstract class PlannedCheck<F> : Criterion<F>, PlannedCheckInfo where F : Feature
{
    public abstract string MissingCapability { get; }
}
