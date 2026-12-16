using RaC.Scaffold.Model;

namespace RaC.Scaffold.Verification;

/// <summary>
/// The models that every pack's golden cases are generated from, by name. Each copies an example of this repository,
/// and RaC.Scaffold.Tests checks that it still matches the example's specification.
/// </summary>
public static class StandardFixtures
{
    /// <summary>The six criteria of examples/Result/Result.Rac.</summary>
    public static ScaffoldModel Result { get; } = new("RESULT",
    [
        new("AC-MAP-001", "Compare the result with the tabulated callback."),
        new("AC-MAP-002", "Compare error payloads."),
        new("AC-MAP-003", "Check the callback log is empty."),
        new("AC-MAP-004", "Check the call count and argument."),
        new("AC-MAP-005", "Compare input state before and after."),
        new("AC-MAP-006", "Compare sequential and composed mappings.")
    ]);

    public static IReadOnlyDictionary<string, ScaffoldModel> All { get; } = new Dictionary<string, ScaffoldModel> { ["result"] = Result };
}
