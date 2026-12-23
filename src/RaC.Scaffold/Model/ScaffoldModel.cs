namespace RaC.Scaffold.Model;

/// <param name="Id">The specification's ID, such as RESULT.</param>
/// <param name="Criteria">In the order of their IDs.</param>
public sealed record ScaffoldModel(string Id, IReadOnlyList<AcceptanceCriterion> Criteria)
{
    /// <summary>
    /// The structure of the product that the specification describes, or null when it was not read. A profile whose
    /// <see cref="Profile.WritesProduct"/> is true writes it next to the tests.
    /// </summary>
    public ProductModel? Product { get; init; }

    /// <summary>
    /// Whether the product is a set of messages that programs exchange, such as a shared package of a system. A profile
    /// that writes the product then writes the JSON of each of its messages (<see cref="Wire"/>) and a test per payload.
    /// </summary>
    public bool IsMessageSet { get; init; }

    /// <summary>The payloads of the messages, valid and invalid, that the tests of a message set decode and encode.</summary>
    public IReadOnlyList<Payload> Payloads { get; init; } = [];

    /// <summary>The ID that every test runner reports, such as RESULT:AC-MAP-001.</summary>
    public string QualifiedId(AcceptanceCriterion criterion) => $"{Id}:{criterion.LocalId}";

    /// <summary>Why the test fails until someone writes it. The same text in every language.</summary>
    public string Failure(AcceptanceCriterion criterion) =>
        $"{QualifiedId(criterion)} — {criterion.How}{(criterion.Missing == null ? "" : $" Missing: {criterion.Missing}.")}";
}

/// <summary>The formalism of a criterion: the base class of its check in the specification.</summary>
public enum CriterionKind
{
    /// <summary>The precondition and the result of one call.</summary>
    Contract,
    /// <summary>A rule that always holds.</summary>
    Invariant,
    /// <summary>A series of actions on a stateful object.</summary>
    Scenario,
    /// <summary>Messages in and out, over time.</summary>
    Process,
    /// <summary>A quantity and its bound.</summary>
    Measure,
    /// <summary>No check can run yet: <see cref="AcceptanceCriterion.Missing"/> says what it needs.</summary>
    Planned,
    /// <summary>Any other class that derives from Criterion.</summary>
    Native
}

/// <param name="LocalId">The ID inside the specification, such as AC-MAP-001.</param>
/// <param name="How">How the criterion is checked, from its description.</param>
public sealed record AcceptanceCriterion(string LocalId, string How)
{
    public CriterionKind Kind { get; init; } = CriterionKind.Planned;

    /// <summary>The ID of the feature it belongs to, such as FEAT-MAP. Null when no check declares one.</summary>
    public string? Feature { get; init; }

    /// <summary>What a measure or a planned check needs before it can run, or null.</summary>
    public string? Missing { get; init; }

    /// <summary>The toggles that must be on or off for the criterion to apply.</summary>
    public IReadOnlyList<ToggleGuard> Guards { get; init; } = [];
}

/// <param name="Key">The toggle's key, such as payment-retry.</param>
public sealed record ToggleGuard(string Key, bool Enabled);
