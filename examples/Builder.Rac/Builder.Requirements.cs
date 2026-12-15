using RaC.Sdk;

namespace Builder.Rac;

public sealed class REQ_001_Require_A_Title_And_Preserve_Section_Order : FunctionalRequirement
{
    public override string Statement => "Build requires a title and preserves section order.";

    public override Intent Intent => new(
        Why: "Readers need a named document with sections in author order.",
        When: "A document is built",
        Where: "Document builder",
        How: "Check missing titles and compare ordered sections.");
}

public sealed class REQ_002_Keep_Built_Documents_Independent : FunctionalRequirement
{
    public override string Statement => "Later edits and builds leave earlier documents unchanged.";

    public override Intent Intent => new(
        Why: "Later edits must leave published documents intact.",
        When: "The builder changes after a successful build",
        Where: "Previously returned documents",
        How: "Read the first document again after a second build.");
}

public sealed record AC_BUILD_001_Require_A_Title() : AcceptanceId(
    Why: "Prevent incomplete documents",
    When: "Build runs before and after setting a title",
    Where: "New builder",
    How: "Check the error and subsequent success.");

public sealed record AC_BUILD_002_Keep_Earlier_Documents_Intact() : AcceptanceId(
    Why: "Prevent shared mutable state",
    When: "A section is added between builds",
    Where: "Reused builder",
    How: "Compare both documents after the second build.");

public sealed record AC_BUILD_003_Match_Builder_State() : AcceptanceId(
    Why: "Preserve title and section order",
    When: "After each generated operation",
    Where: "Builder histories",
    How: "Compare build results to current state and check for mutation.");
