using RaC.Sdk;

namespace Result.Rac;

// ---- Requirements ----

public sealed class REQ_001_Represent_Outcomes_Explicitly : FunctionalRequirement
{
    public override string Statement => "A result is a success with a value or a failure with its errors, and it never changes once made.";

    public override Intent Intent => new(
        Why: "Callers must see failure in the type instead of through exceptions or null.",
        When: "An operation reports its outcome",
        Where: "Result, ValidatedResult and TypedResult",
        How: "Check the state, the value, the errors, equality and concurrent reads.");
}

public sealed class REQ_002_Consume_Outcomes_Safely : FunctionalRequirement
{
    public override string Statement => "Match, ValueOrThrow, ValueOrDefault and ValueOrElse give the value of a success and handle a failure explicitly.";

    public override Intent Intent => new(
        Why: "Callers must not read a value that a failure does not have.",
        When: "A result is consumed",
        Where: "Match, ValueOrThrow, ValueOrDefault and ValueOrElse",
        How: "Check which callback runs and what each method returns on both states.");
}

public sealed class REQ_003_Transform_Successes_Only : FunctionalRequirement
{
    public override string Statement => "Map, Bind and Then change a success and pass a failure on untouched, without calling the callback.";

    public override Intent Intent => new(
        Why: "Callers chain steps and must get the first failure unchanged.",
        When: "A step is chained onto a result",
        Where: "Map, Bind, Then and their async forms",
        How: "Compare the results on both states, count the callbacks, and check the functor and monad laws.");
}

public sealed class REQ_004_Handle_Failures : FunctionalRequirement
{
    public override string Statement => "Recover turns a failure into a success, and Ensure turns a success that breaks a rule into a failure.";

    public override Intent Intent => new(
        Why: "Callers must be able to fall back on a value or reject a value without leaving the chain.",
        When: "A failure is recovered or a success is checked",
        Where: "Recover and Ensure",
        How: "Compare the results on both states, and check that a failure skips the predicate.");
}

public sealed class REQ_005_Observe_Without_Changing : FunctionalRequirement
{
    public override string Statement => "Tap and TapError run a side effect on one state and return the result unchanged.";

    public override Intent Intent => new(
        Why: "Callers log and audit inside a chain without changing it.",
        When: "A side effect runs inside a chain",
        Where: "Tap, TapError and their async forms",
        How: "Record the calls and compare the returned result with the input.");
}

public sealed class REQ_006_Aggregate_Validations : FunctionalRequirement
{
    public override string Statement => "Combine joins two to seven validated results into one, with every value or every error.";

    public override Intent Intent => new(
        Why: "Callers validate independent inputs and report all their errors at once.",
        When: "Several validated results are combined",
        Where: "Result.Combine",
        How: "Compare the tuple of values, and count and order the merged errors.");
}

public sealed class REQ_007_Convert_Expected_Exceptions : FunctionalRequirement
{
    public override string Statement => "FromTry turns the expected exception of a call into a failure and lets any other exception through.";

    public override Intent Intent => new(
        Why: "Callers wrap code that throws without hiding the exceptions they did not expect.",
        When: "A call that may throw is wrapped",
        Where: "Result.FromTry and Result.FromTryAsync",
        How: "Throw the expected exception, another one, or none.");
}

public sealed class REQ_008_Keep_Async_Pipelines_Equivalent : FunctionalRequirement
{
    public override string Statement => "Every async form, and every form that continues a pending result, gives what the synchronous form gives.";

    public override Intent Intent => new(
        Why: "Callers chain asynchronous steps without awaiting each one.",
        When: "A pending result is continued",
        Where: "The Async extensions of results and of tasks of results",
        How: "Compare each async form with the synchronous one on both states.");
}

// ---- Acceptance criteria ----

public sealed record AC_STATE_001_Report_The_State() : AcceptanceId(
    Why: "Tell successes from failures",
    When: "A result of any kind is made",
    Where: "IsSuccess and IsFailure, also through IResult",
    How: "Check that IsFailure is the opposite of IsSuccess.");

public sealed record AC_STATE_002_Hold_The_Value() : AcceptanceId(
    Why: "Give the value back",
    When: "A success is made",
    Where: "Value, ValidationResults and ValidationResult",
    How: "Compare the value, and check that a success has no errors.");

public sealed record AC_STATE_003_Copy_The_Validation_Error() : AcceptanceId(
    Why: "Keep the failure immutable",
    When: "A validated failure is made",
    Where: "ValidatedResult.Failure",
    How: "Change the member names after the call and compare the stored error.");

public sealed record AC_STATE_004_Hold_The_Error() : AcceptanceId(
    Why: "Give the error back",
    When: "A typed failure is made",
    Where: "TypedResult.Failure",
    How: "Compare the error.");

public sealed record AC_STATE_005_Compare_As_Values() : AcceptanceId(
    Why: "Use results as values",
    When: "Two results are compared",
    Where: "Result and TypedResult",
    How: "Compare equality and hash codes of equal and different states.");

public sealed record AC_STATE_006_Read_Concurrently() : AcceptanceId(
    Why: "Share results between threads",
    When: "Many threads read one result",
    Where: "Value, ValidationResults and Match",
    How: "Read in parallel and compare every read.");

public sealed record AC_MATCH_001_Call_One_Branch() : AcceptanceId(
    Why: "Handle both states in one expression",
    When: "Match is called",
    Where: "Result, ValidatedResult and TypedResult",
    How: "Check which callback runs, with what, and what Match returns.");

public sealed record AC_MATCH_002_Call_One_Branch_Async() : AcceptanceId(
    Why: "Handle both states with async callbacks",
    When: "MatchAsync is called",
    Where: "Result, ValidatedResult and TypedResult",
    How: "Check which callback runs, with what, and what MatchAsync returns.");

public sealed record AC_MAP_001_Transform_The_Value() : AcceptanceId(
    Why: "Change a success",
    When: "Map receives a success",
    Where: "ValidatedResult and TypedResult",
    How: "Compare the mapped value.");

public sealed record AC_MAP_002_Pass_Failures_On() : AcceptanceId(
    Why: "Keep the first failure",
    When: "Map receives a failure",
    Where: "ValidatedResult and TypedResult",
    How: "Compare the errors and check that the mapper never runs.");

public sealed record AC_MAP_003_Map_Asynchronously() : AcceptanceId(
    Why: "Change a success with an async mapper",
    When: "MapAsync receives a result",
    Where: "ValidatedResult and TypedResult",
    How: "Compare with Map on both states.");

public sealed record AC_MAP_004_Obey_The_Functor_Laws() : AcceptanceId(
    Why: "Allow equivalent chains",
    When: "Mappers are composed",
    Where: "ValidatedResult and TypedResult",
    How: "Compare Map(id) with the input, and Map(f).Map(g) with Map(g after f).");

public sealed record AC_BIND_001_Chain_Successes() : AcceptanceId(
    Why: "Continue with a step that can fail",
    When: "Bind receives a success",
    Where: "ValidatedResult and TypedResult",
    How: "Compare with the binder's result, success or failure.");

public sealed record AC_BIND_002_Stop_At_Failures() : AcceptanceId(
    Why: "Keep the first failure",
    When: "Bind receives a failure",
    Where: "ValidatedResult and TypedResult",
    How: "Compare the errors and check that the binder never runs.");

public sealed record AC_BIND_003_Then_Is_Bind() : AcceptanceId(
    Why: "Read chains in order",
    When: "Then or ThenAsync is called",
    Where: "ValidatedResult and TypedResult",
    How: "Compare with Bind and BindAsync on both states.");

public sealed record AC_BIND_004_Bind_Asynchronously() : AcceptanceId(
    Why: "Continue with an async step that can fail",
    When: "BindAsync receives a result",
    Where: "ValidatedResult and TypedResult",
    How: "Compare with Bind on both states.");

public sealed record AC_BIND_005_Obey_The_Monad_Laws() : AcceptanceId(
    Why: "Allow equivalent chains",
    When: "Binders are composed",
    Where: "ValidatedResult and TypedResult",
    How: "Check left identity, right identity and associativity.");

public sealed record AC_RECOVER_001_Recover_From_Failures() : AcceptanceId(
    Why: "Fall back on a value",
    When: "Recover receives a result",
    Where: "ValidatedResult and TypedResult",
    How: "Compare the recovered success, and check that a success is left as it is.");

public sealed record AC_RECOVER_002_Recover_Asynchronously() : AcceptanceId(
    Why: "Fall back on a value computed asynchronously",
    When: "RecoverAsync receives a result",
    Where: "ValidatedResult and TypedResult",
    How: "Compare with Recover on both states.");

public sealed record AC_TAP_001_Observe_Successes() : AcceptanceId(
    Why: "Log a success",
    When: "Tap receives a result",
    Where: "ValidatedResult and TypedResult",
    How: "Record the calls and compare the returned result with the input.");

public sealed record AC_TAP_002_Observe_Failures() : AcceptanceId(
    Why: "Log a failure",
    When: "TapError receives a result",
    Where: "ValidatedResult and TypedResult",
    How: "Record the calls and compare the returned result with the input.");

public sealed record AC_TAP_003_Observe_Asynchronously() : AcceptanceId(
    Why: "Log with an async side effect",
    When: "TapAsync or TapErrorAsync receives a result",
    Where: "ValidatedResult and TypedResult",
    How: "Compare with Tap and TapError on both states.");

public sealed record AC_ENSURE_001_Keep_Valid_Successes() : AcceptanceId(
    Why: "Let valid values through",
    When: "The predicate of Ensure holds",
    Where: "ValidatedResult.Ensure",
    How: "Compare the returned result with the input.");

public sealed record AC_ENSURE_002_Reject_Invalid_Successes() : AcceptanceId(
    Why: "Turn a rule into a failure",
    When: "The predicate of Ensure fails",
    Where: "ValidatedResult.Ensure, with a fixed or a computed error",
    How: "Compare the error of the failure.");

public sealed record AC_ENSURE_003_Pass_Failures_On() : AcceptanceId(
    Why: "Keep the first failure",
    When: "Ensure receives a failure",
    Where: "ValidatedResult.Ensure",
    How: "Compare the errors and check that the predicate never runs.");

public sealed record AC_VALUE_001_Throw_Without_A_Value() : AcceptanceId(
    Why: "Fail loudly when a missing value is read",
    When: "ValueOrThrow is called",
    Where: "ValidatedResult and TypedResult",
    How: "Compare the value of a success, and the exception and message of a failure.");

public sealed record AC_VALUE_002_Fall_Back_On_A_Default() : AcceptanceId(
    Why: "Read a value in every state",
    When: "ValueOrDefault is called",
    Where: "ValidatedResult and TypedResult",
    How: "Compare the value of a success and the fallback of a failure.");

public sealed record AC_VALUE_003_Compute_A_Fallback() : AcceptanceId(
    Why: "Read a value computed from the errors",
    When: "ValueOrElse is called",
    Where: "ValidatedResult and TypedResult",
    How: "Compare the results, and check that the fallback runs only on a failure, with its errors.");

public sealed record AC_PIPE_001_Continue_Validated_Tasks() : AcceptanceId(
    Why: "Chain without awaiting each step",
    When: "A task of a validated result is continued",
    Where: "MapAsync, BindAsync, ThenAsync, RecoverAsync, TapAsync, TapErrorAsync and MatchAsync of tasks",
    How: "Compare with the synchronous form on the awaited result, on both states.");

public sealed record AC_PIPE_002_Continue_Typed_Tasks() : AcceptanceId(
    Why: "Chain without awaiting each step",
    When: "A task of a typed result is continued",
    Where: "MapAsync, BindAsync, ThenAsync, RecoverAsync, TapAsync, TapErrorAsync and MatchAsync of tasks",
    How: "Compare with the synchronous form on the awaited result, on both states.");

public sealed record AC_COMBINE_001_Join_Successes() : AcceptanceId(
    Why: "Use several valid inputs together",
    When: "Two to seven successes are combined",
    Where: "Result.Combine",
    How: "Compare the tuple with the values, in order.");

public sealed record AC_COMBINE_002_Merge_Every_Error() : AcceptanceId(
    Why: "Report all errors at once",
    When: "At least one combined result is a failure",
    Where: "Result.Combine",
    How: "Compare the errors with those of the inputs, in order, and the first one with ValidationResult.");

public sealed record AC_COMBINE_003_Keep_Merged_Errors() : AcceptanceId(
    Why: "Keep every error through a chain",
    When: "A combined failure is chained or consumed",
    Where: "Map, Bind, Recover, TapError and ValueOrElse",
    How: "Compare the errors that reach each callback with the merged ones.");

public sealed record AC_TRY_001_Return_The_Value() : AcceptanceId(
    Why: "Wrap a call that does not throw",
    When: "The factory returns",
    Where: "Result.FromTry",
    How: "Compare the value of the success.");

public sealed record AC_TRY_002_Catch_The_Expected_Exception() : AcceptanceId(
    Why: "Turn an expected exception into a failure",
    When: "The factory throws the expected exception or a subclass",
    Where: "Result.FromTry",
    How: "Compare the error of the failure with the thrown exception.");

public sealed record AC_TRY_003_Let_Other_Exceptions_Through() : AcceptanceId(
    Why: "Keep unexpected exceptions visible",
    When: "The factory throws another exception",
    Where: "Result.FromTry",
    How: "Check that the same exception reaches the caller.");

public sealed record AC_TRY_004_Wrap_Asynchronously() : AcceptanceId(
    Why: "Wrap an async call",
    When: "FromTryAsync awaits the factory",
    Where: "Result.FromTryAsync",
    How: "Compare with FromTry for a value, the expected exception and another one.");
