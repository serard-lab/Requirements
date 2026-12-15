using System.Collections.Immutable;

namespace RaC.Sdk;

public enum Priority { Must, Should, Could, Wont }
public enum Kind { Functional, Quality, Constraint, Interface }
public enum Level { Business, Stakeholder, System, Software, Component }
public enum Quality { Performance, Reliability, Security, Usability, Maintainability, Availability }
public enum Severity { Negligible, Minor, Major, Critical, Catastrophic }
public enum Likelihood { Rare, Occasional, Frequent }
public enum Detectability { Easy, Moderate, Difficult }
public enum Volatility { Stable, Evolving, Experimental }
public enum Origin { Stakeholder, Decision, Contract, Incident, Regulation, Standard, Hazard }

public sealed record Actor(string Role);
public sealed record Intent(string Why, Actor? Who = null, string? When = null,
    string? Where = null, string? How = null, string? BusinessValue = null);

public sealed record Classification(Level Level = Level.Component, Priority Priority = Priority.Must,
    Assurance? RaiseTo = null, Severity? Criticality = null, Volatility? Volatility = null)
{
    public ImmutableArray<string> Tags { get; init; } = [];
}

public sealed record Source(Origin Origin, string Reference, string? Clause = null);
public sealed record RiskAssessment(Severity Severity, Likelihood Likelihood,
    Detectability Detectability, string Consequence);

public sealed record ReviewPolicy(int MinimumApprovers);
public sealed record Governance(string? Owner = null, TimeSpan? ReviewInterval = null,
    Version? IntroducedIn = null, Version? DeprecatedIn = null, Version? RemovedIn = null,
    string? ChangeReason = null, ReviewPolicy? Review = null)
{
    public ImmutableArray<string> Stakeholders { get; init; } = [];
}

public sealed record Applicability
{
    public static Applicability Always { get; } = new();
    public static Applicability When<T>(bool enabled = true) where T : Toggle =>
        Always.And<T>(enabled);

    public Applicability And<T>(bool enabled = true) where T : Toggle =>
        this with { Switches = Switches.Add(typeof(T), enabled) };

    public ImmutableDictionary<Type, bool> Switches { get; private init; } = ImmutableDictionary<Type, bool>.Empty;
    public ImmutableArray<string> Environments { get; init; } = [];
    public ImmutableArray<string> Configurations { get; init; } = [];
    public DateOnly? EffectiveFrom { get; init; }
    public DateOnly? EffectiveUntil { get; init; }
    public ImmutableArray<string> Preconditions { get; init; } = [];
    public ImmutableArray<string> Postconditions { get; init; } = [];
    public ImmutableArray<string> Exceptions { get; init; } = [];
    public ImmutableArray<string> Exclusions { get; init; } = [];

    public bool AppliesTo(ExecutionScope scope) =>
        (EffectiveFrom is null || scope.Date >= EffectiveFrom) &&
        (EffectiveUntil is null || scope.Date <= EffectiveUntil) &&
        (Environments.IsEmpty || Environments.Contains(scope.Environment)) &&
        (Configurations.IsEmpty || Configurations.Contains(scope.Configuration)) &&
        Switches.All(pair => scope.Switches[pair.Key] == pair.Value);
}

public sealed record ExecutionScope(string Target, string Configuration, string Environment,
    DateOnly Date, ImmutableDictionary<Type, bool> Switches);

public abstract class Requirement : IRacId
{
    public string Id => RacId.Format(GetType());
    public virtual string Title => GetType().Name[(Id.Length + 1)..].Replace('_', ' ');
    public virtual string? Summary => null;
    public virtual Version? Version => null;
    public virtual ImmutableArray<string> Aliases => [];
    public abstract string Statement { get; }
    public abstract Intent Intent { get; }
    public abstract Kind Kind { get; }
    public virtual Classification Classification => new();
    public virtual ImmutableArray<Source> Sources => [];
    public virtual ImmutableArray<string> Assumptions => [];
    public virtual ImmutableArray<string> References => [];
    public virtual Applicability Applicability => Applicability.Always;
    public virtual RiskAssessment? Risk => null;
    public virtual VerificationStrategy Verification => RaC.Sdk.Verification.Test;
    public virtual Governance Governance => new();
    public virtual Lifecycle Lifecycle => Lifecycle.Active;
}

public abstract class FunctionalRequirement : Requirement
{
    public sealed override Kind Kind => Kind.Functional;
}

public abstract class ConstraintRequirement : Requirement
{
    public sealed override Kind Kind => Kind.Constraint;
}

public abstract class InterfaceRequirement : Requirement
{
    public sealed override Kind Kind => Kind.Interface;
}

public abstract class QualityRequirement : Requirement
{
    public sealed override Kind Kind => Kind.Quality;
    public abstract Quality Quality { get; }
}

public abstract class ReliabilityRequirement : QualityRequirement
{
    public sealed override Quality Quality => Quality.Reliability;
}

public abstract class SecurityRequirement : QualityRequirement
{
    public sealed override Quality Quality => Quality.Security;
}

public abstract class AvailabilityRequirement : QualityRequirement
{
    public sealed override Quality Quality => Quality.Availability;
}

public abstract class PerformanceRequirement : QualityRequirement
{
    public sealed override Quality Quality => Quality.Performance;
    public abstract Measurement Measurement { get; }
    public abstract EnvironmentProfile Environment { get; }
    public sealed override VerificationStrategy Verification => RaC.Sdk.Verification.Measure;
}

public abstract class ThroughputRequirement : PerformanceRequirement
{
    public abstract int MinimumOperationsPerSecond { get; }
}

public abstract class LatencyRequirement : PerformanceRequirement
{
    public abstract TimeSpan MaximumLatency { get; }
    public abstract Percentile Percentile { get; }
    public virtual TimeSpan? Goal => null;
}
