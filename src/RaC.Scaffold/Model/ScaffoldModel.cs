namespace RaC.Scaffold.Model;

/// <param name="Id">The specification's ID, such as RESULT.</param>
/// <param name="Criteria">In the order of their IDs.</param>
public sealed record ScaffoldModel(string Id, IReadOnlyList<AcceptanceCriterion> Criteria)
{
    /// <summary>The ID that every test runner reports, such as RESULT:AC-MAP-001.</summary>
    public string QualifiedId(AcceptanceCriterion criterion) => $"{Id}:{criterion.LocalId}";

    /// <summary>Why the test fails until someone writes it. The same text in every language.</summary>
    public string Failure(AcceptanceCriterion criterion) => $"{QualifiedId(criterion)} — {criterion.How}";
}

/// <param name="LocalId">The ID inside the specification, such as AC-MAP-001.</param>
/// <param name="How">How the criterion is checked, from its description.</param>
public sealed record AcceptanceCriterion(string LocalId, string How);
