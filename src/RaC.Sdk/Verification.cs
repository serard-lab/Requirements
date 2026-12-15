using System.Collections.Immutable;

namespace RaC.Sdk;

public enum Method { Test, Inspection, Analysis, Demonstration, FormalProof, Process, Property, Mutation, Fuzzing, Measure, Recovery, PortableOracle }

public abstract record VerificationStrategy
{
    private protected VerificationStrategy() { }
    public abstract bool IsMetBy(IReadOnlySet<Method> evidence);

    public sealed record Required(Method Method) : VerificationStrategy
    {
        public override bool IsMetBy(IReadOnlySet<Method> evidence) => evidence.Contains(Method);
    }

    public sealed record Group : VerificationStrategy
    {
        public bool RequireAll { get; }
        public ImmutableArray<VerificationStrategy> Children { get; }

        internal Group(bool requireAll, VerificationStrategy[] children)
        {
            if (children.Length == 0 || children.Any(child => child is null))
                throw new ArgumentException("Supply at least one verification strategy.", nameof(children));
            RequireAll = requireAll;
            Children = [.. children];
        }

        public override bool IsMetBy(IReadOnlySet<Method> evidence) => RequireAll
            ? Children.All(child => child.IsMetBy(evidence))
            : Children.Any(child => child.IsMetBy(evidence));
    }
}

public static class Verification
{
    public static VerificationStrategy Recovery => new VerificationStrategy.Required(Method.Recovery);
    public static VerificationStrategy PortableOracle => new VerificationStrategy.Required(Method.PortableOracle);
    public static VerificationStrategy Test => new VerificationStrategy.Required(Method.Test);
    public static VerificationStrategy Inspection => new VerificationStrategy.Required(Method.Inspection);
    public static VerificationStrategy Analysis => new VerificationStrategy.Required(Method.Analysis);
    public static VerificationStrategy Demonstration => new VerificationStrategy.Required(Method.Demonstration);
    public static VerificationStrategy FormalProof => new VerificationStrategy.Required(Method.FormalProof);
    public static VerificationStrategy Process => new VerificationStrategy.Required(Method.Process);
    public static VerificationStrategy Property => new VerificationStrategy.Required(Method.Property);
    public static VerificationStrategy Mutation => new VerificationStrategy.Required(Method.Mutation);
    public static VerificationStrategy Fuzzing => new VerificationStrategy.Required(Method.Fuzzing);
    public static VerificationStrategy Measure => new VerificationStrategy.Required(Method.Measure);
    public static VerificationStrategy AllOf(params VerificationStrategy[] children) => new VerificationStrategy.Group(true, children);
    public static VerificationStrategy OneOf(params VerificationStrategy[] children) => new VerificationStrategy.Group(false, children);
}

public enum ApprovalStatus { Pending, Approved, Rejected }
public enum VerificationStatus { NotRun, Passed, Failed, Inconclusive }
public enum CompletenessStatus { Missing, Partial, Complete }
public enum FreshnessStatus { Unknown, Stale, Current }
public enum SatisfactionStatus { Unknown, Satisfied, Unsatisfied }

public sealed record Evidence(Method Method, string RunId, string Digest);
public sealed record Approval(string Approver, string SubjectDigest, DateTimeOffset SignedAt);
public sealed record RequirementEvaluation(Type Requirement, ExecutionScope Scope,
    ApprovalStatus Approval, VerificationStatus Verification, CompletenessStatus Completeness,
    FreshnessStatus Freshness, SatisfactionStatus Satisfaction, Assurance EffectiveAssurance,
    ImmutableArray<Evidence> Evidence, ImmutableArray<Approval> Approvals);

// This is a planning policy. A risk rule adds obligations without weakening the declared strategy.
public sealed record RequirementPolicy(Style Style, Assurance Assurance)
{
    public ImmutableDictionary<Severity, VerificationStrategy> RiskRules { get; init; }
        = ImmutableDictionary<Severity, VerificationStrategy>.Empty;

    public Assurance EffectiveAssurance(Requirement requirement) =>
        requirement.Classification.RaiseTo is { } level && level > Assurance ? level : Assurance;

    public ReviewPolicy RequiredReview(Requirement requirement) =>
        new(Math.Max(EffectiveAssurance(requirement) >= Assurance.High ? 2 : 1,
            requirement.Governance.Review?.MinimumApprovers ?? 1));

    public VerificationStrategy RequiredEvidence(Requirement requirement)
    {
        var strategy = requirement.Verification;
        if (requirement.Risk is { } risk && RiskRules.TryGetValue(risk.Severity, out var additional))
            strategy = Verification.AllOf(strategy, additional);
        return strategy;
    }

    public IEnumerable<string> Validate(Requirement requirement)
    {
        if (string.IsNullOrWhiteSpace(requirement.Statement)) yield return "Missing statement";
        if (string.IsNullOrWhiteSpace(requirement.Intent.Why)) yield return "Missing rationale";
        if (Style == Style.Business && string.IsNullOrWhiteSpace(requirement.Governance.Owner))
            yield return "Missing business owner";
        if (Style == Style.Industrial && requirement.Sources.IsEmpty &&
            !requirement.GetType().GetInterfaces().Any(IsParent))
            yield return "Missing source or parent";
        if (requirement.Sources.Any(s => string.IsNullOrWhiteSpace(s.Reference)))
            yield return "Empty source reference";
        if (requirement.Classification.RaiseTo < Assurance) yield return "Assurance cannot decrease";
        if (EffectiveAssurance(requirement) >= Assurance.High && Style != Style.Industrial)
            yield return "High assurance requires industrial style";
        if (requirement.Applicability.EffectiveUntil < requirement.Applicability.EffectiveFrom)
            yield return "Inverted applicability dates";
        if (requirement.Governance.ReviewInterval <= TimeSpan.Zero) yield return "Invalid review interval";
        if (requirement.Governance.Review?.MinimumApprovers <= 0) yield return "Invalid approver count";
        if (requirement is ThroughputRequirement { MinimumOperationsPerSecond: <= 0 })
            yield return "Invalid throughput threshold";
    }

    private static bool IsParent(Type edge) => edge.IsGenericType &&
        (edge.GetGenericTypeDefinition() == typeof(IRefines<>) ||
         edge.GetGenericTypeDefinition() == typeof(IPartOf<>) ||
         edge.GetGenericTypeDefinition() == typeof(IDerivedFrom<>));
}
