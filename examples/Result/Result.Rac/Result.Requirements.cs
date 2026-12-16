using RaC.Sdk;

namespace Result.Rac;

public sealed class REQ_001_Preserve_Business_Errors : FunctionalRequirement
{
    public override string Statement => "Map preserves a business error without replacing or transforming it.";

    public override Intent Intent => new(
        Why: "Callers need the original error to recover.",
        When: "Map receives an error",
        Where: "Result.Map",
        How: "Compare the error variant and payload with the input.");
}

public sealed class REQ_002_Limit_Map_Side_Effects : FunctionalRequirement
{
    public override string Statement => "Map leaves its input unchanged and calls the callback once on success and never on error.";

    public override Intent Intent => new(
        Why: "Callers rely on predictable effects when chaining operations.",
        When: "Map handles a success or error",
        Where: "Result.Map",
        How: "Observe callback arguments and compare input state before and after.");
}

public sealed class REQ_003_Transform_Success_Values : FunctionalRequirement
{
    public override string Statement => "Map returns the transformed success value and preserves function composition.";

    public override Intent Intent => new(
        Why: "Callers must be able to compose transformations consistently.",
        When: "Map receives a success",
        Where: "Result.Map",
        How: "Compare the callback output and check the composition law.");
}

public sealed record AC_MAP_001_Transform_Success() : AcceptanceId(
    Why: "Return the transformed value",
    When: "Input is a success",
    Where: "Result.Map",
    How: "Compare the result with the tabulated callback.");

public sealed record AC_MAP_002_Keep_Original_Error() : AcceptanceId(
    Why: "Preserve failure details",
    When: "Input is an error",
    Where: "Result.Map",
    How: "Compare error payloads.");

public sealed record AC_MAP_003_Skip_Callback_On_Error() : AcceptanceId(
    Why: "Avoid unintended effects",
    When: "Input is an error",
    Where: "Result.Map",
    How: "Check the callback log is empty.");

public sealed record AC_MAP_004_Call_Once_On_Success() : AcceptanceId(
    Why: "Avoid repeated effects",
    When: "Input is a success",
    Where: "Result.Map",
    How: "Check the call count and argument.");

public sealed record AC_MAP_005_Preserve_Input() : AcceptanceId(
    Why: "Allow input reuse",
    When: "Map returns",
    Where: "Result.Map",
    How: "Compare input state before and after.");

public sealed record AC_MAP_006_Preserve_Composition() : AcceptanceId(
    Why: "Allow equivalent transformation chains",
    When: "Two callbacks are composed",
    Where: "Result.Map",
    How: "Compare sequential and composed mappings.");
