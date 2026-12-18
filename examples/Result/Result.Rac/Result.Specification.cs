using System.ComponentModel.DataAnnotations;
using Result.CSharp;
using RaC.Sdk;
// Inside the namespace Result.Rac, the name Result is the namespace Result.
using PlainResult = global::Result.CSharp.Result;

namespace Result.Rac;

[Spec("0.2.0", Style.Simple, Assurance.Standard)]
public sealed class ResultSpecification : Specification
{
    public override Type Subject => typeof(Result<>);

    public override IReadOnlyList<NeutralName> Names => ResultNames.All;

    public override IReadOnlyList<Operation> Operations =>
    [
        Operation.Bind(() => PlainResult.Success()).Named("SUCCESS").For<FEAT_STATE>(),
        Operation.Bind(() => PlainResult.Failure()).Named("FAILURE").For<FEAT_STATE>(),
        Operation.Bind((int value) => Result<int>.Success(value)).Named("SUCCESS-VALIDATED").For<FEAT_STATE>(),
        Operation.Bind((ValidationResult error) => Result<int>.Failure(error)).Named("FAILURE-VALIDATED").For<FEAT_STATE>(),
        Operation.Bind((int value) => Result<int, string>.Success(value)).Named("SUCCESS-TYPED").For<FEAT_STATE>(),
        Operation.Bind((string error) => Result<int, string>.Failure(error)).Named("FAILURE-TYPED").For<FEAT_STATE>(),
        Operation.Bind((Result<int> r) => r.ValueOrThrow()).Named("VALUE-OR-THROW").For<FEAT_VALUE>(),
        Operation.Bind((Result<int, string> r) => r.ValueOrThrow()).Named("VALUE-OR-THROW-TYPED").For<FEAT_VALUE>(),

        Operation.Bind((PlainResult r, Func<int> s, Func<int> f) => r.Match(s, f)).Named("MATCH-PLAIN").For<FEAT_MATCH>(),
        Operation.Bind((PlainResult r, Func<Task<int>> s, Func<Task<int>> f) => r.MatchAsync(s, f)).Named("MATCH-ASYNC-PLAIN").For<FEAT_MATCH>(),
        Operation.Bind((Result<int> r, Func<int, int> s, Func<IReadOnlyList<ValidationResult>, int> f) => r.Match(s, f)).Named("MATCH").For<FEAT_MATCH>(),
        Operation.Bind((Result<int> r, Func<int, Task<int>> s, Func<IReadOnlyList<ValidationResult>, Task<int>> f) => r.MatchAsync(s, f)).Named("MATCH-ASYNC").For<FEAT_MATCH>(),
        Operation.Bind((Result<int, string> r, Func<int, int> s, Func<string, int> f) => r.Match(s, f)).Named("MATCH-TYPED").For<FEAT_MATCH>(),
        Operation.Bind((Result<int, string> r, Func<int, Task<int>> s, Func<string, Task<int>> f) => r.MatchAsync(s, f)).Named("MATCH-ASYNC-TYPED").For<FEAT_MATCH>(),

        Operation.Bind((Result<int> r, Func<int, int> f) => r.Map(f)).Named("MAP").For<FEAT_MAP>(),
        Operation.Bind((Result<int> r, Func<int, Task<int>> f) => r.MapAsync(f)).Named("MAP-ASYNC").For<FEAT_MAP>(),
        Operation.Bind((Result<int, string> r, Func<int, int> f) => r.Map(f)).Named("MAP-TYPED").For<FEAT_MAP>(),
        Operation.Bind((Result<int, string> r, Func<int, Task<int>> f) => r.MapAsync(f)).Named("MAP-ASYNC-TYPED").For<FEAT_MAP>(),

        Operation.Bind((Result<int> r, Func<int, Result<int>> f) => r.Bind(f)).Named("BIND").For<FEAT_BIND>(),
        Operation.Bind((Result<int> r, Func<int, Result<int>> f) => r.Then(f)).Named("THEN").For<FEAT_BIND>(),
        Operation.Bind((Result<int> r, Func<int, Task<Result<int>>> f) => r.BindAsync(f)).Named("BIND-ASYNC").For<FEAT_BIND>(),
        Operation.Bind((Result<int> r, Func<int, Task<Result<int>>> f) => r.ThenAsync(f)).Named("THEN-ASYNC").For<FEAT_BIND>(),
        Operation.Bind((Result<int, string> r, Func<int, Result<int, string>> f) => r.Bind(f)).Named("BIND-TYPED").For<FEAT_BIND>(),
        Operation.Bind((Result<int, string> r, Func<int, Result<int, string>> f) => r.Then(f)).Named("THEN-TYPED").For<FEAT_BIND>(),
        Operation.Bind((Result<int, string> r, Func<int, Task<Result<int, string>>> f) => r.BindAsync(f)).Named("BIND-ASYNC-TYPED").For<FEAT_BIND>(),
        Operation.Bind((Result<int, string> r, Func<int, Task<Result<int, string>>> f) => r.ThenAsync(f)).Named("THEN-ASYNC-TYPED").For<FEAT_BIND>(),

        Operation.Bind((Result<int> r, Func<IReadOnlyList<ValidationResult>, int> f) => r.Recover(f)).Named("RECOVER").For<FEAT_RECOVER>(),
        Operation.Bind((Result<int> r, Func<IReadOnlyList<ValidationResult>, Task<int>> f) => r.RecoverAsync(f)).Named("RECOVER-ASYNC").For<FEAT_RECOVER>(),
        Operation.Bind((Result<int, string> r, Func<string, int> f) => r.Recover(f)).Named("RECOVER-TYPED").For<FEAT_RECOVER>(),
        Operation.Bind((Result<int, string> r, Func<string, Task<int>> f) => r.RecoverAsync(f)).Named("RECOVER-ASYNC-TYPED").For<FEAT_RECOVER>(),

        Operation.Bind((Result<int> r, Action<int> a) => r.Tap(a)).Named("TAP").For<FEAT_TAP>(),
        Operation.Bind((Result<int> r, Func<int, Task> a) => r.TapAsync(a)).Named("TAP-ASYNC").For<FEAT_TAP>(),
        Operation.Bind((Result<int> r, Action<IReadOnlyList<ValidationResult>> a) => r.TapError(a)).Named("TAP-ERROR").For<FEAT_TAP>(),
        Operation.Bind((Result<int> r, Func<IReadOnlyList<ValidationResult>, Task> a) => r.TapErrorAsync(a)).Named("TAP-ERROR-ASYNC").For<FEAT_TAP>(),
        Operation.Bind((Result<int, string> r, Action<int> a) => r.Tap(a)).Named("TAP-TYPED").For<FEAT_TAP>(),
        Operation.Bind((Result<int, string> r, Func<int, Task> a) => r.TapAsync(a)).Named("TAP-ASYNC-TYPED").For<FEAT_TAP>(),
        Operation.Bind((Result<int, string> r, Action<string> a) => r.TapError(a)).Named("TAP-ERROR-TYPED").For<FEAT_TAP>(),
        Operation.Bind((Result<int, string> r, Func<string, Task> a) => r.TapErrorAsync(a)).Named("TAP-ERROR-ASYNC-TYPED").For<FEAT_TAP>(),

        Operation.Bind((Result<int> r, Func<int, bool> p, Func<ValidationResult> e) => r.Ensure(p, e)).Named("ENSURE").For<FEAT_ENSURE>(),
        Operation.Bind((Result<int> r, Func<int, bool> p, Func<int, ValidationResult> e) => r.Ensure(p, e)).Named("ENSURE-FROM-VALUE").For<FEAT_ENSURE>(),

        Operation.Bind((Result<int> r, int fallback) => r.ValueOrDefault(fallback)).Named("VALUE-OR-DEFAULT").For<FEAT_VALUE>(),
        Operation.Bind((Result<int> r, Func<IReadOnlyList<ValidationResult>, int> f) => r.ValueOrElse(f)).Named("VALUE-OR-ELSE").For<FEAT_VALUE>(),
        Operation.Bind((Result<int, string> r, int fallback) => r.ValueOrDefault(fallback)).Named("VALUE-OR-DEFAULT-TYPED").For<FEAT_VALUE>(),
        Operation.Bind((Result<int, string> r, Func<string, int> f) => r.ValueOrElse(f)).Named("VALUE-OR-ELSE-TYPED").For<FEAT_VALUE>(),

        Operation.Bind((Task<Result<int>> t, Func<int, int> f) => t.MapAsync(f)).Named("MAP-TASK").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Func<int, Task<int>> f) => t.MapAsync(f)).Named("MAP-TASK-ASYNC").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Func<int, Result<int>> f) => t.BindAsync(f)).Named("BIND-TASK").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Func<int, Task<Result<int>>> f) => t.BindAsync(f)).Named("BIND-TASK-ASYNC").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Func<int, Result<int>> f) => t.ThenAsync(f)).Named("THEN-TASK").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Func<IReadOnlyList<ValidationResult>, int> f) => t.RecoverAsync(f)).Named("RECOVER-TASK").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Action<int> a) => t.TapAsync(a)).Named("TAP-TASK").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Action<IReadOnlyList<ValidationResult>> a) => t.TapErrorAsync(a)).Named("TAP-ERROR-TASK").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int>> t, Func<int, int> s, Func<IReadOnlyList<ValidationResult>, int> f) => t.MatchAsync(s, f)).Named("MATCH-TASK").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Func<int, int> f) => t.MapAsync(f)).Named("MAP-TASK-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Func<int, Task<int>> f) => t.MapAsync(f)).Named("MAP-TASK-ASYNC-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Func<int, Result<int, string>> f) => t.BindAsync(f)).Named("BIND-TASK-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Func<int, Task<Result<int, string>>> f) => t.BindAsync(f)).Named("BIND-TASK-ASYNC-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Func<int, Result<int, string>> f) => t.ThenAsync(f)).Named("THEN-TASK-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Func<string, int> f) => t.RecoverAsync(f)).Named("RECOVER-TASK-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Action<int> a) => t.TapAsync(a)).Named("TAP-TASK-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Action<string> a) => t.TapErrorAsync(a)).Named("TAP-ERROR-TASK-TYPED").For<FEAT_PIPELINE>(),
        Operation.Bind((Task<Result<int, string>> t, Func<int, int> s, Func<string, int> f) => t.MatchAsync(s, f)).Named("MATCH-TASK-TYPED").For<FEAT_PIPELINE>(),

        Operation.Bind((Result<int> a, Result<int> b) => PlainResult.Combine(a, b)).Named("COMBINE-2").For<FEAT_COMBINE>(),
        Operation.Bind((Result<int> a, Result<int> b, Result<int> c) => PlainResult.Combine(a, b, c)).Named("COMBINE-3").For<FEAT_COMBINE>(),
        Operation.Bind((Result<int> a, Result<int> b, Result<int> c, Result<int> d) => PlainResult.Combine(a, b, c, d)).Named("COMBINE-4").For<FEAT_COMBINE>(),
        Operation.Bind((Result<int> a, Result<int> b, Result<int> c, Result<int> d, Result<int> e) =>
            PlainResult.Combine(a, b, c, d, e)).Named("COMBINE-5").For<FEAT_COMBINE>(),
        Operation.Bind((Result<int> a, Result<int> b, Result<int> c, Result<int> d, Result<int> e, Result<int> f) =>
            PlainResult.Combine(a, b, c, d, e, f)).Named("COMBINE-6").For<FEAT_COMBINE>(),
        Operation.Bind((Result<int> a, Result<int> b, Result<int> c, Result<int> d, Result<int> e, Result<int> f, Result<int> g) =>
            PlainResult.Combine(a, b, c, d, e, f, g)).Named("COMBINE-7").For<FEAT_COMBINE>(),

        Operation.Bind((Func<int> f) => PlainResult.FromTry<int, InvalidOperationException>(f)).Named("FROM-TRY").For<FEAT_TRY>(),
        Operation.Bind((Func<Task<int>> f) => PlainResult.FromTryAsync<int, InvalidOperationException>(f)).Named("FROM-TRY-ASYNC").For<FEAT_TRY>()
    ];
}

// ---- Features ----

public sealed class FEAT_STATE : Feature, ISatisfies<REQ_001_Represent_Outcomes_Explicitly>
{
    public override string Title => "Make and read results";
}

public sealed class FEAT_MATCH : Feature, ISatisfies<REQ_002_Consume_Outcomes_Safely>, ISatisfies<REQ_008_Keep_Async_Pipelines_Equivalent>
{
    public override string Title => "Handle both states";
}

public sealed class FEAT_VALUE : Feature, ISatisfies<REQ_002_Consume_Outcomes_Safely>
{
    public override string Title => "Read a value with a fallback";
}

public sealed class FEAT_MAP : Feature, ISatisfies<REQ_003_Transform_Successes_Only>, ISatisfies<REQ_008_Keep_Async_Pipelines_Equivalent>
{
    public override string Title => "Transform the value";
}

public sealed class FEAT_BIND : Feature, ISatisfies<REQ_003_Transform_Successes_Only>, ISatisfies<REQ_008_Keep_Async_Pipelines_Equivalent>
{
    public override string Title => "Chain steps that can fail";
}

public sealed class FEAT_RECOVER : Feature, ISatisfies<REQ_004_Handle_Failures>, ISatisfies<REQ_008_Keep_Async_Pipelines_Equivalent>
{
    public override string Title => "Recover from a failure";
}

public sealed class FEAT_ENSURE : Feature, ISatisfies<REQ_004_Handle_Failures>
{
    public override string Title => "Check a value";
}

public sealed class FEAT_TAP : Feature, ISatisfies<REQ_005_Observe_Without_Changing>, ISatisfies<REQ_008_Keep_Async_Pipelines_Equivalent>
{
    public override string Title => "Run side effects";
}

public sealed class FEAT_PIPELINE : Feature, ISatisfies<REQ_008_Keep_Async_Pipelines_Equivalent>
{
    public override string Title => "Continue pending results";
}

public sealed class FEAT_COMBINE : Feature, ISatisfies<REQ_006_Aggregate_Validations>
{
    public override string Title => "Combine validations";
}

public sealed class FEAT_TRY : Feature, ISatisfies<REQ_007_Convert_Expected_Exceptions>, ISatisfies<REQ_008_Keep_Async_Pipelines_Equivalent>
{
    public override string Title => "Wrap calls that throw";
}

// ---- Samples ----

/// <summary>The values that the checks use, and the comparisons that results need.</summary>
internal static class Samples
{
    /// <summary>A value of a kind: 42, or "value-42".</summary>
    public static T Of<T>(int number = 42) where T : notnull
    {
        if (typeof(T) == typeof(int)) return (T)(object)number;
        if (typeof(T) == typeof(string)) return (T)(object)$"value-{number}";
        throw new NotSupportedException($"No sample for {typeof(T)}.");
    }

    /// <summary>A validation error: "error-1" about Member1.</summary>
    public static ValidationResult Error(int number = 1) => new($"error-{number}", [$"Member{number}"]);

    public static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

    /// <summary>Validation errors compare by their message and their members, in order.</summary>
    public static bool SameErrors(IEnumerable<ValidationResult> left, IEnumerable<ValidationResult> right) =>
        left.Select(Describe).SequenceEqual(right.Select(Describe));

    /// <summary>Two validated results with the same state, value or errors. Their lists of errors are distinct objects.</summary>
    public static bool Same<T>(Result<T> left, Result<T> right) where T : notnull =>
        left.IsSuccess == right.IsSuccess &&
        (left.IsSuccess ? EqualityComparer<T>.Default.Equals(left.Value, right.Value) : SameErrors(left.ValidationResults, right.ValidationResults));

    private static string Describe(ValidationResult error) => $"{error.ErrorMessage}|{string.Join(",", error.MemberNames)}";
}

// ---- State ----

[Id(typeof(AC_STATE_001_Report_The_State))]
public sealed class ReportState<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_STATE>,
    IVerifies<REQ_001_Represent_Outcomes_Explicitly>
    where T : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        IResult[] all =
        [
            PlainResult.Success(), PlainResult.Failure(),
            Result<T>.Success(Samples.Of<T>()), Result<T>.Failure(Samples.Error()),
            Result<T, E>.Success(Samples.Of<T>()), Result<T, E>.Failure(Samples.Of<E>())
        ];
        Expect(all.Select(result => result.IsSuccess).SequenceEqual([true, false, true, false, true, false]));
        Expect(all.All(result => result.IsFailure == !result.IsSuccess));
    }
}

[Id(typeof(AC_STATE_002_Hold_The_Value))]
public sealed class HoldValue<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_STATE>,
    IVerifies<REQ_001_Represent_Outcomes_Explicitly>
    where T : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        var validated = Result<T>.Success(value);
        Expect(validated.IsSuccess && EqualityComparer<T>.Default.Equals(validated.Value, value));
        Expect(validated.ValidationResults.Count == 0 && validated.ValidationResult is null);
        var typed = Result<T, E>.Success(value);
        Expect(typed.IsSuccess && EqualityComparer<T>.Default.Equals(typed.Value, value));
    }
}

[Id(typeof(AC_STATE_003_Copy_The_Validation_Error))]
public sealed class CopyValidationError<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_STATE>,
    IVerifies<REQ_001_Represent_Outcomes_Explicitly>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var members = new List<string> { "Field" };
        var failure = Result<T>.Failure(new ValidationResult("err", members));
        members.Add("Other");
        Expect(failure.IsFailure && failure.ValidationResults.Count == 1);
        Expect(failure.ValidationResult!.ErrorMessage == "err" && failure.ValidationResult.MemberNames.SequenceEqual(["Field"]));
        // A validation error without members is kept too.
        var bare = Result<T>.Failure(new ValidationResult("bare"));
        Expect(bare.IsFailure && bare.ValidationResult!.ErrorMessage == "bare" && !bare.ValidationResult.MemberNames.Any());
    }
}

[Id(typeof(AC_STATE_004_Hold_The_Error))]
public sealed class HoldError<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_STATE>,
    IVerifies<REQ_001_Represent_Outcomes_Explicitly>
    where T : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var error = Samples.Of<E>();
        var failure = Result<T, E>.Failure(error);
        Expect(failure.IsFailure && EqualityComparer<E>.Default.Equals(failure.Error, error));
    }
}

[Id(typeof(AC_VALUE_001_Throw_Without_A_Value))]
public sealed class ThrowWithoutValue<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_VALUE>,
    IVerifies<REQ_002_Consume_Outcomes_Safely>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        Expect(EqualityComparer<T>.Default.Equals(Result<T>.Success(value).ValueOrThrow(), value));
        Expect(EqualityComparer<T>.Default.Equals(Result<T, string>.Success(value).ValueOrThrow(), value));
        Expect(Throws(() => Result<T>.Failure(Samples.Error()).ValueOrThrow()) is InvalidOperationException);
        // The message of a typed failure names its error.
        var error = new InvalidOperationException("boom");
        Expect(Throws(() => Result<T, InvalidOperationException>.Failure(error).ValueOrThrow()) is InvalidOperationException thrown &&
            thrown.Message.Contains(error.ToString(), StringComparison.Ordinal));
    }

    private static Exception? Throws(Func<T> read)
    {
        try { read(); return null; }
        catch (Exception exception) { return exception; }
    }
}

[Id(typeof(AC_STATE_005_Compare_As_Values))]
public sealed class CompareAsValues<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_STATE>,
    IVerifies<REQ_001_Represent_Outcomes_Explicitly>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        Expect(PlainResult.Success() == PlainResult.Success() && PlainResult.Failure() == PlainResult.Failure());
        Expect(PlainResult.Success() != PlainResult.Failure());
        Expect(PlainResult.Success().GetHashCode() == PlainResult.Success().GetHashCode());
        Expect(new HashSet<PlainResult> { PlainResult.Success(), PlainResult.Failure(), PlainResult.Success() }.Count == 2);

        Expect(Result<T, string>.Success(Samples.Of<T>(1)) == Result<T, string>.Success(Samples.Of<T>(1)));
        Expect(Result<T, string>.Success(Samples.Of<T>(1)) != Result<T, string>.Success(Samples.Of<T>(2)));
        Expect(Result<T, string>.Failure("e") == Result<T, string>.Failure("e"));
        Expect(Result<T, string>.Failure("e1") != Result<T, string>.Failure("e2"));
        Expect(Result<T, string>.Success(Samples.Of<T>(1)) != Result<T, string>.Failure("e"));
        Expect(Result<T, string>.Success(Samples.Of<T>(1)).GetHashCode() == Result<T, string>.Success(Samples.Of<T>(1)).GetHashCode());
    }
}

[Id(typeof(AC_STATE_006_Read_Concurrently))]
public sealed class ReadConcurrently : Invariant<FEAT_STATE>,
    IVerifies<REQ_001_Represent_Outcomes_Explicitly>
{
    public override void Verify(ExecutionScope scope)
    {
        var success = Result<string>.Success("hello");
        var failure = Result<string>.Failure(new ValidationResult("err", ["Field"]));
        var reads = Samples.Wait(Task.WhenAll(Enumerable.Range(0, 500).Select(_ => Task.Run(() =>
            (Value: success.ValueOrThrow(), Errors: failure.ValidationResults.Count, Branch: success.Match(_ => 1, _ => 2))))));
        Expect(reads.All(read => read == ("hello", 1, 1)));
    }
}

// ---- Match ----

[Id(typeof(AC_MATCH_001_Call_One_Branch))]
public sealed class CallOneBranch<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MATCH>,
    IVerifies<REQ_002_Consume_Outcomes_Safely>
    where T : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        Expect(PlainResult.Success().Match(() => "success", () => "failure") == "success");
        Expect(PlainResult.Failure().Match(() => "success", () => "failure") == "failure");

        var value = Samples.Of<T>();
        Expect(Result<T>.Success(value).Match(v => (object)v, _ => "failure").Equals(value));
        var error = Samples.Error();
        Expect(Result<T>.Failure(error).Match(_ => (object)"success", errors => errors).Equals("success") == false);
        Expect(Result<T>.Failure(error).Match(_ => [], errors => errors) is { Count: 1 } received &&
            Samples.SameErrors(received, [error]));

        Expect(Result<T, E>.Success(value).Match(v => (object)v, _ => "failure").Equals(value));
        var typedError = Samples.Of<E>();
        Expect(Result<T, E>.Failure(typedError).Match(_ => (object)"success", e => e).Equals(typedError));
    }
}

[Id(typeof(AC_MATCH_002_Call_One_Branch_Async))]
public sealed class CallOneBranchAsync<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MATCH>,
    IVerifies<REQ_002_Consume_Outcomes_Safely>, IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        static Task<object> Of(object value) => Task.FromResult(value);
        Expect((string)Samples.Wait(PlainResult.Success().MatchAsync(() => Of("success"), () => Of("failure"))) == "success");
        Expect((string)Samples.Wait(PlainResult.Failure().MatchAsync(() => Of("success"), () => Of("failure"))) == "failure");

        var value = Samples.Of<T>();
        Expect(Samples.Wait(Result<T>.Success(value).MatchAsync(v => Of(v), _ => Of("failure"))).Equals(value));
        var error = Samples.Error();
        Expect(Samples.Wait(Result<T>.Failure(error).MatchAsync(_ => Of("success"), errors => Of(errors))) is IReadOnlyList<ValidationResult> received &&
            Samples.SameErrors(received, [error]));

        Expect(Samples.Wait(Result<T, E>.Success(value).MatchAsync(v => Of(v), _ => Of("failure"))).Equals(value));
        var typedError = Samples.Of<E>();
        Expect(Samples.Wait(Result<T, E>.Failure(typedError).MatchAsync(_ => Of("success"), e => Of(e))).Equals(typedError));
    }
}

// ---- Map ----

[Id(typeof(AC_MAP_001_Transform_The_Value))]
public sealed class TransformValue<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] U> : Contract<FEAT_MAP>,
    IVerifies<REQ_003_Transform_Successes_Only>
    where T : notnull where U : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var expected = Samples.Of<U>(84);
        var validated = Result<T>.Success(Samples.Of<T>()).Map(_ => expected);
        Expect(validated.IsSuccess && EqualityComparer<U>.Default.Equals(validated.Value, expected));
        var typed = Result<T, string>.Success(Samples.Of<T>()).Map(_ => expected);
        Expect(typed == Result<U, string>.Success(expected));
    }
}

[Id(typeof(AC_MAP_002_Pass_Failures_On))]
public sealed class MapPassesFailures<[Domain(typeof(int), typeof(string))] U, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_MAP>,
    IVerifies<REQ_003_Transform_Successes_Only>
    where U : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var calls = 0;
        U Mapper(string _) { calls++; return Samples.Of<U>(); }
        var error = Samples.Error();
        var validated = Result<string>.Failure(error).Map(Mapper);
        Expect(validated.IsFailure && Samples.SameErrors(validated.ValidationResults, [error]));
        var typedError = Samples.Of<E>();
        Expect(Result<string, E>.Failure(typedError).Map(Mapper) == Result<U, E>.Failure(typedError));
        Expect(calls == 0);
    }
}

[Id(typeof(AC_MAP_003_Map_Asynchronously))]
public sealed class MapAsynchronously<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] U> : Contract<FEAT_MAP>,
    IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull where U : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        U Mapper(T value) => Samples.Of<U>(value.ToString()!.Length);
        foreach (var input in new[] { Result<T>.Success(Samples.Of<T>()), Result<T>.Failure(Samples.Error()) })
            Expect(Samples.Same(Samples.Wait(input.MapAsync(value => Task.FromResult(Mapper(value)))), input.Map(Mapper)));
        foreach (var input in new[] { Result<T, string>.Success(Samples.Of<T>()), Result<T, string>.Failure("e") })
            Expect(Samples.Wait(input.MapAsync(value => Task.FromResult(Mapper(value)))) == input.Map(Mapper));
    }
}

[Id(typeof(AC_MAP_004_Obey_The_Functor_Laws))]
public sealed class FunctorLaws<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] U,
    [Domain(typeof(int), typeof(string))] V> : Invariant<FEAT_MAP>,
    IVerifies<REQ_003_Transform_Successes_Only>
    where T : notnull where U : notnull where V : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        U F(T x) => Samples.Of<U>(x.ToString()!.Length + 1);
        V G(U y) => Samples.Of<V>(y.ToString()!.Length + 2);
        foreach (var r in new[] { Result<T>.Success(Samples.Of<T>()), Result<T>.Failure(Samples.Error()) })
        {
            Expect(Samples.Same(r.Map(x => x), r));
            Expect(Samples.Same(r.Map(F).Map(G), r.Map(x => G(F(x)))));
        }
        foreach (var r in new[] { Result<T, string>.Success(Samples.Of<T>()), Result<T, string>.Failure("e") })
        {
            Expect(r.Map(x => x) == r);
            Expect(r.Map(F).Map(G) == r.Map(x => G(F(x))));
        }
    }
}

// ---- Bind and Then ----

[Id(typeof(AC_BIND_001_Chain_Successes))]
public sealed class ChainSuccesses<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] U> : Contract<FEAT_BIND>,
    IVerifies<REQ_003_Transform_Successes_Only>
    where T : notnull where U : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        var next = Result<U>.Success(Samples.Of<U>(7));
        var stop = Result<U>.Failure(Samples.Error(2));
        Expect(Samples.Same(Result<T>.Success(value).Bind(_ => next), next));
        Expect(Samples.Same(Result<T>.Success(value).Bind(_ => stop), stop));
        var received = new List<T>();
        _ = Result<T>.Success(value).Bind(x => { received.Add(x); return next; });
        Expect(received.SequenceEqual([value]));

        Expect(Result<T, string>.Success(value).Bind(_ => Result<U, string>.Success(Samples.Of<U>(7))) == Result<U, string>.Success(Samples.Of<U>(7)));
        Expect(Result<T, string>.Success(value).Bind(_ => Result<U, string>.Failure("stop")) == Result<U, string>.Failure("stop"));
    }
}

[Id(typeof(AC_BIND_002_Stop_At_Failures))]
public sealed class StopAtFailures<[Domain(typeof(int), typeof(string))] U, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_BIND>,
    IVerifies<REQ_003_Transform_Successes_Only>
    where U : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var calls = 0;
        var error = Samples.Error();
        var validated = Result<string>.Failure(error).Bind(_ => { calls++; return Result<U>.Success(Samples.Of<U>()); });
        Expect(validated.IsFailure && Samples.SameErrors(validated.ValidationResults, [error]));
        var typedError = Samples.Of<E>();
        Expect(Result<string, E>.Failure(typedError).Bind(_ => { calls++; return Result<U, E>.Success(Samples.Of<U>()); }) == Result<U, E>.Failure(typedError));
        Expect(calls == 0);
    }
}

[Id(typeof(AC_BIND_003_Then_Is_Bind))]
public sealed class ThenIsBind<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_BIND>,
    IVerifies<REQ_003_Transform_Successes_Only>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        Result<int> Binder(T value) => value.ToString()!.Length > 2 ? Result<int>.Success(value.ToString()!.Length) : Result<int>.Failure(Samples.Error(3));
        Result<int, string> TypedBinder(T value) => value.ToString()!.Length > 2 ? Result<int, string>.Success(value.ToString()!.Length) : Result<int, string>.Failure("short");
        foreach (var input in new[] { Result<T>.Success(Samples.Of<T>(1)), Result<T>.Success(Samples.Of<T>(1000)), Result<T>.Failure(Samples.Error()) })
        {
            Expect(Samples.Same(input.Then(Binder), input.Bind(Binder)));
            Expect(Samples.Same(Samples.Wait(input.ThenAsync(value => Task.FromResult(Binder(value)))), input.Bind(Binder)));
        }
        foreach (var input in new[] { Result<T, string>.Success(Samples.Of<T>(1)), Result<T, string>.Success(Samples.Of<T>(1000)), Result<T, string>.Failure("e") })
        {
            Expect(input.Then(TypedBinder) == input.Bind(TypedBinder));
            Expect(Samples.Wait(input.ThenAsync(value => Task.FromResult(TypedBinder(value)))) == input.Bind(TypedBinder));
        }
    }
}

[Id(typeof(AC_BIND_004_Bind_Asynchronously))]
public sealed class BindAsynchronously<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_BIND>,
    IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        Result<int> Binder(T value) => value.ToString()!.Length > 2 ? Result<int>.Success(value.ToString()!.Length) : Result<int>.Failure(Samples.Error(3));
        Result<int, string> TypedBinder(T value) => value.ToString()!.Length > 2 ? Result<int, string>.Success(value.ToString()!.Length) : Result<int, string>.Failure("short");
        foreach (var input in new[] { Result<T>.Success(Samples.Of<T>(1)), Result<T>.Success(Samples.Of<T>(1000)), Result<T>.Failure(Samples.Error()) })
            Expect(Samples.Same(Samples.Wait(input.BindAsync(value => Task.FromResult(Binder(value)))), input.Bind(Binder)));
        foreach (var input in new[] { Result<T, string>.Success(Samples.Of<T>(1)), Result<T, string>.Success(Samples.Of<T>(1000)), Result<T, string>.Failure("e") })
            Expect(Samples.Wait(input.BindAsync(value => Task.FromResult(TypedBinder(value)))) == input.Bind(TypedBinder));
    }
}

[Id(typeof(AC_BIND_005_Obey_The_Monad_Laws))]
public sealed class MonadLaws<[Domain(typeof(int), typeof(string))] T> : Invariant<FEAT_BIND>,
    IVerifies<REQ_003_Transform_Successes_Only>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        Result<string> F(T x) => x.ToString()!.Length % 2 == 0 ? Result<string>.Success($"f{x}") : Result<string>.Failure(Samples.Error(5));
        Result<int> G(string y) => y.Length > 3 ? Result<int>.Success(y.Length) : Result<int>.Failure(Samples.Error(6));
        foreach (var number in new[] { 1, 10, 100, 1000 })
        {
            var value = Samples.Of<T>(number);
            Expect(Samples.Same(Result<T>.Success(value).Bind(F), F(value)));
        }
        foreach (var r in new[] { Result<T>.Success(Samples.Of<T>(1)), Result<T>.Success(Samples.Of<T>(10)), Result<T>.Failure(Samples.Error()) })
        {
            Expect(Samples.Same(r.Bind(Result<T>.Success), r));
            Expect(Samples.Same(r.Bind(F).Bind(G), r.Bind(x => F(x).Bind(G))));
        }

        Result<string, string> TF(T x) => x.ToString()!.Length % 2 == 0 ? Result<string, string>.Success($"f{x}") : Result<string, string>.Failure("odd");
        Result<int, string> TG(string y) => y.Length > 3 ? Result<int, string>.Success(y.Length) : Result<int, string>.Failure("short");
        foreach (var number in new[] { 1, 10, 100, 1000 })
            Expect(Result<T, string>.Success(Samples.Of<T>(number)).Bind(TF) == TF(Samples.Of<T>(number)));
        foreach (var r in new[] { Result<T, string>.Success(Samples.Of<T>(1)), Result<T, string>.Success(Samples.Of<T>(10)), Result<T, string>.Failure("e") })
        {
            Expect(r.Bind(Result<T, string>.Success) == r);
            Expect(r.Bind(TF).Bind(TG) == r.Bind(x => TF(x).Bind(TG)));
        }
    }
}

// ---- Recover ----

[Id(typeof(AC_RECOVER_001_Recover_From_Failures))]
public sealed class RecoverFromFailures<[Domain(typeof(int), typeof(string))] T, [Domain(typeof(int), typeof(string))] E> : Contract<FEAT_RECOVER>,
    IVerifies<REQ_004_Handle_Failures>
    where T : notnull where E : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var fallback = Samples.Of<T>(7);
        var error = Samples.Error();
        var seen = new List<IReadOnlyList<ValidationResult>>();
        var recovered = Result<T>.Failure(error).Recover(errors => { seen.Add(errors); return fallback; });
        Expect(Samples.Same(recovered, Result<T>.Success(fallback)));
        Expect(seen.Count == 1 && Samples.SameErrors(seen[0], [error]));
        var success = Result<T>.Success(Samples.Of<T>());
        Expect(Samples.Same(success.Recover(_ => { seen.Add([]); return fallback; }), success) && seen.Count == 1);

        var typedError = Samples.Of<E>();
        var typedSeen = new List<E>();
        Expect(Result<T, E>.Failure(typedError).Recover(e => { typedSeen.Add(e); return fallback; }) == Result<T, E>.Success(fallback));
        var typedSuccess = Result<T, E>.Success(Samples.Of<T>());
        Expect(typedSuccess.Recover(e => { typedSeen.Add(e); return fallback; }) == typedSuccess);
        Expect(typedSeen.SequenceEqual([typedError]));
    }
}

[Id(typeof(AC_RECOVER_002_Recover_Asynchronously))]
public sealed class RecoverAsynchronously<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_RECOVER>,
    IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        T Recovery(IReadOnlyList<ValidationResult> errors) => Samples.Of<T>(errors.Count + 10);
        T TypedRecovery(string error) => Samples.Of<T>(error.Length + 10);
        foreach (var input in new[] { Result<T>.Success(Samples.Of<T>()), Result<T>.Failure(Samples.Error()) })
            Expect(Samples.Same(Samples.Wait(input.RecoverAsync(errors => Task.FromResult(Recovery(errors)))), input.Recover(Recovery)));
        foreach (var input in new[] { Result<T, string>.Success(Samples.Of<T>()), Result<T, string>.Failure("e") })
            Expect(Samples.Wait(input.RecoverAsync(error => Task.FromResult(TypedRecovery(error)))) == input.Recover(TypedRecovery));
    }
}

// ---- Tap ----

[Id(typeof(AC_TAP_001_Observe_Successes))]
public sealed class ObserveSuccesses<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_TAP>,
    IVerifies<REQ_005_Observe_Without_Changing>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        var seen = new List<T>();
        var success = Result<T>.Success(value);
        Expect(ReferenceEquals(success.Tap(seen.Add), success) || Samples.Same(success.Tap(_ => { }), success));
        var failure = Result<T>.Failure(Samples.Error());
        Expect(Samples.Same(failure.Tap(seen.Add), failure));
        var typedSuccess = Result<T, string>.Success(value);
        Expect(typedSuccess.Tap(seen.Add) == typedSuccess);
        var typedFailure = Result<T, string>.Failure("e");
        Expect(typedFailure.Tap(seen.Add) == typedFailure);
        Expect(seen.SequenceEqual([value, value]));
    }
}

[Id(typeof(AC_TAP_002_Observe_Failures))]
public sealed class ObserveFailures<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_TAP>,
    IVerifies<REQ_005_Observe_Without_Changing>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var error = Samples.Error();
        var seen = new List<IReadOnlyList<ValidationResult>>();
        var failure = Result<T>.Failure(error);
        Expect(Samples.Same(failure.TapError(seen.Add), failure));
        var success = Result<T>.Success(Samples.Of<T>());
        Expect(Samples.Same(success.TapError(seen.Add), success));
        Expect(seen.Count == 1 && Samples.SameErrors(seen[0], [error]));

        var typedSeen = new List<string>();
        var typedFailure = Result<T, string>.Failure("e");
        Expect(typedFailure.TapError(typedSeen.Add) == typedFailure);
        var typedSuccess = Result<T, string>.Success(Samples.Of<T>());
        Expect(typedSuccess.TapError(typedSeen.Add) == typedSuccess);
        Expect(typedSeen.SequenceEqual(["e"]));
    }
}

[Id(typeof(AC_TAP_003_Observe_Asynchronously))]
public sealed class ObserveAsynchronously<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_TAP>,
    IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        foreach (var input in new[] { Result<T>.Success(Samples.Of<T>()), Result<T>.Failure(Samples.Error()) })
        {
            var sync = new List<object>();
            var async = new List<object>();
            var expected = input.Tap(v => sync.Add(v)).TapError(e => sync.Add(e.Count));
            var actual = Samples.Wait(Samples.Wait(input.TapAsync(v => { async.Add(v); return Task.CompletedTask; }))
                .TapErrorAsync(e => { async.Add(e.Count); return Task.CompletedTask; }));
            Expect(Samples.Same(actual, expected) && sync.SequenceEqual(async));
        }
        foreach (var input in new[] { Result<T, string>.Success(Samples.Of<T>()), Result<T, string>.Failure("e") })
        {
            var sync = new List<object>();
            var async = new List<object>();
            var expected = input.Tap(v => sync.Add(v)).TapError(e => sync.Add(e));
            var actual = Samples.Wait(Samples.Wait(input.TapAsync(v => { async.Add(v); return Task.CompletedTask; }))
                .TapErrorAsync(e => { async.Add(e); return Task.CompletedTask; }));
            Expect(actual == expected && sync.SequenceEqual(async));
        }
    }
}

// ---- Ensure ----

[Id(typeof(AC_ENSURE_001_Keep_Valid_Successes))]
public sealed class KeepValidSuccesses<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_ENSURE>,
    IVerifies<REQ_004_Handle_Failures>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var success = Result<T>.Success(Samples.Of<T>());
        Expect(Samples.Same(success.Ensure(_ => true, () => Samples.Error(9)), success));
        Expect(Samples.Same(success.Ensure(_ => true, _ => Samples.Error(9)), success));
    }
}

[Id(typeof(AC_ENSURE_002_Reject_Invalid_Successes))]
public sealed class RejectInvalidSuccesses<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_ENSURE>,
    IVerifies<REQ_004_Handle_Failures>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        var success = Result<T>.Success(value);
        var rejected = success.Ensure(_ => false, () => Samples.Error(9));
        Expect(rejected.IsFailure && Samples.SameErrors(rejected.ValidationResults, [Samples.Error(9)]));
        var computed = success.Ensure(_ => false, v => new ValidationResult($"rejected {v}", ["Value"]));
        Expect(computed.IsFailure && Samples.SameErrors(computed.ValidationResults, [new ValidationResult($"rejected {value}", ["Value"])]));
    }
}

[Id(typeof(AC_ENSURE_003_Pass_Failures_On))]
public sealed class EnsurePassesFailures<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_ENSURE>,
    IVerifies<REQ_004_Handle_Failures>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var calls = 0;
        var failure = Result<T>.Failure(Samples.Error());
        Expect(Samples.Same(failure.Ensure(_ => { calls++; return false; }, () => Samples.Error(9)), failure));
        Expect(Samples.Same(failure.Ensure(_ => { calls++; return false; }, _ => Samples.Error(9)), failure));
        Expect(calls == 0);
    }
}

// ---- Values with a fallback ----

[Id(typeof(AC_VALUE_002_Fall_Back_On_A_Default))]
public sealed class FallBackOnDefault<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_VALUE>,
    IVerifies<REQ_002_Consume_Outcomes_Safely>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        var fallback = Samples.Of<T>(7);
        var comparer = EqualityComparer<T>.Default;
        Expect(comparer.Equals(Result<T>.Success(value).ValueOrDefault(fallback), value));
        Expect(comparer.Equals(Result<T>.Failure(Samples.Error()).ValueOrDefault(fallback), fallback));
        Expect(comparer.Equals(Result<T, string>.Success(value).ValueOrDefault(fallback), value));
        Expect(comparer.Equals(Result<T, string>.Failure("e").ValueOrDefault(fallback), fallback));
    }
}

[Id(typeof(AC_VALUE_003_Compute_A_Fallback))]
public sealed class ComputeFallback<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_VALUE>,
    IVerifies<REQ_002_Consume_Outcomes_Safely>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        var comparer = EqualityComparer<T>.Default;
        var seen = new List<object>();
        T Fallback(IReadOnlyList<ValidationResult> errors) { seen.Add(errors.Count); return Samples.Of<T>(errors.Count + 10); }
        T TypedFallback(string error) { seen.Add(error); return Samples.Of<T>(error.Length + 10); }
        Expect(comparer.Equals(Result<T>.Success(value).ValueOrElse(Fallback), value));
        Expect(comparer.Equals(Result<T>.Failure(Samples.Error()).ValueOrElse(Fallback), Samples.Of<T>(11)));
        Expect(comparer.Equals(Result<T, string>.Success(value).ValueOrElse(TypedFallback), value));
        Expect(comparer.Equals(Result<T, string>.Failure("ee").ValueOrElse(TypedFallback), Samples.Of<T>(12)));
        Expect(seen.SequenceEqual([(object)1, "ee"]));
    }
}

// ---- Pipelines of tasks ----

[Id(typeof(AC_PIPE_001_Continue_Validated_Tasks))]
public sealed class ContinueValidatedTasks<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_PIPELINE>,
    IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        int Mapper(T value) => value.ToString()!.Length;
        Result<int> Binder(T value) => value.ToString()!.Length > 2 ? Result<int>.Success(1) : Result<int>.Failure(Samples.Error(3));
        T Recovery(IReadOnlyList<ValidationResult> errors) => Samples.Of<T>(errors.Count + 10);
        foreach (var input in new[] { Result<T>.Success(Samples.Of<T>(1)), Result<T>.Success(Samples.Of<T>(1000)), Result<T>.Failure(Samples.Error()) })
        {
            Task<Result<T>> Pending() => Task.FromResult(input);
            Expect(Samples.Same(Samples.Wait(Pending().MapAsync(Mapper)), input.Map(Mapper)));
            Expect(Samples.Same(Samples.Wait(Pending().MapAsync(value => Task.FromResult(Mapper(value)))), input.Map(Mapper)));
            Expect(Samples.Same(Samples.Wait(Pending().BindAsync(Binder)), input.Bind(Binder)));
            Expect(Samples.Same(Samples.Wait(Pending().BindAsync(value => Task.FromResult(Binder(value)))), input.Bind(Binder)));
            Expect(Samples.Same(Samples.Wait(Pending().ThenAsync(Binder)), input.Bind(Binder)));
            Expect(Samples.Same(Samples.Wait(Pending().RecoverAsync(Recovery)), input.Recover(Recovery)));
            var sync = new List<object>();
            var async = new List<object>();
            var expected = input.Tap(v => sync.Add(v)).TapError(e => sync.Add(e.Count));
            var actual = Samples.Wait(Pending().TapAsync(v => async.Add(v)).TapErrorAsync(e => async.Add(e.Count)));
            Expect(Samples.Same(actual, expected) && sync.SequenceEqual(async));
            Expect(Samples.Wait(Pending().MatchAsync(v => $"ok {v}", e => $"failed {e.Count}")) == input.Match(v => $"ok {v}", e => $"failed {e.Count}"));
        }
    }
}

[Id(typeof(AC_PIPE_002_Continue_Typed_Tasks))]
public sealed class ContinueTypedTasks<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_PIPELINE>,
    IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        int Mapper(T value) => value.ToString()!.Length;
        Result<int, string> Binder(T value) => value.ToString()!.Length > 2 ? Result<int, string>.Success(1) : Result<int, string>.Failure("short");
        T Recovery(string error) => Samples.Of<T>(error.Length + 10);
        foreach (var input in new[] { Result<T, string>.Success(Samples.Of<T>(1)), Result<T, string>.Success(Samples.Of<T>(1000)), Result<T, string>.Failure("e") })
        {
            Task<Result<T, string>> Pending() => Task.FromResult(input);
            Expect(Samples.Wait(Pending().MapAsync(Mapper)) == input.Map(Mapper));
            Expect(Samples.Wait(Pending().MapAsync(value => Task.FromResult(Mapper(value)))) == input.Map(Mapper));
            Expect(Samples.Wait(Pending().BindAsync(Binder)) == input.Bind(Binder));
            Expect(Samples.Wait(Pending().BindAsync(value => Task.FromResult(Binder(value)))) == input.Bind(Binder));
            Expect(Samples.Wait(Pending().ThenAsync(Binder)) == input.Bind(Binder));
            Expect(Samples.Wait(Pending().RecoverAsync(Recovery)) == input.Recover(Recovery));
            var sync = new List<object>();
            var async = new List<object>();
            var expected = input.Tap(v => sync.Add(v)).TapError(e => sync.Add(e));
            var actual = Samples.Wait(Pending().TapAsync(v => async.Add(v)).TapErrorAsync(e => async.Add(e)));
            Expect(actual == expected && sync.SequenceEqual(async));
            Expect(Samples.Wait(Pending().MatchAsync(v => $"ok {v}", e => $"failed {e}")) == input.Match(v => $"ok {v}", e => $"failed {e}"));
        }
    }
}

// ---- Combine ----

[Id(typeof(AC_COMBINE_001_Join_Successes))]
public sealed class JoinSuccesses : Contract<FEAT_COMBINE>,
    IVerifies<REQ_006_Aggregate_Validations>
{
    public override void Verify(ExecutionScope scope)
    {
        static Result<int> S(int value) => Result<int>.Success(value);
        Expect(PlainResult.Combine(S(1), Result<string>.Success("two")) is { IsSuccess: true, Value: (1, "two") });
        Expect(PlainResult.Combine(S(1), S(2), S(3)).Value == (1, 2, 3));
        Expect(PlainResult.Combine(S(1), S(2), S(3), S(4)).Value == (1, 2, 3, 4));
        Expect(PlainResult.Combine(S(1), S(2), S(3), S(4), S(5)).Value == (1, 2, 3, 4, 5));
        Expect(PlainResult.Combine(S(1), S(2), S(3), S(4), S(5), S(6)).Value == (1, 2, 3, 4, 5, 6));
        Expect(PlainResult.Combine(S(1), S(2), S(3), S(4), S(5), S(6), S(7)).Value == (1, 2, 3, 4, 5, 6, 7));
    }
}

[Id(typeof(AC_COMBINE_002_Merge_Every_Error))]
public sealed class MergeEveryError : Invariant<FEAT_COMBINE>,
    IVerifies<REQ_006_Aggregate_Validations>
{
    public override void Verify(ExecutionScope scope)
    {
        // Every pattern of failures for each arity: the errors are those of the failed inputs, in the order of the inputs.
        for (var arity = 2; arity <= 7; arity++)
        for (var pattern = 1; pattern < 1 << arity; pattern++)
        {
            var inputs = Enumerable.Range(0, arity)
                .Select(index => (pattern & 1 << index) != 0 ? Result<int>.Failure(Samples.Error(index + 1)) : Result<int>.Success(index))
                .ToArray();
            IReadOnlyList<ValidationResult> errors = arity switch
            {
                2 => PlainResult.Combine(inputs[0], inputs[1]).ValidationResults,
                3 => PlainResult.Combine(inputs[0], inputs[1], inputs[2]).ValidationResults,
                4 => PlainResult.Combine(inputs[0], inputs[1], inputs[2], inputs[3]).ValidationResults,
                5 => PlainResult.Combine(inputs[0], inputs[1], inputs[2], inputs[3], inputs[4]).ValidationResults,
                6 => PlainResult.Combine(inputs[0], inputs[1], inputs[2], inputs[3], inputs[4], inputs[5]).ValidationResults,
                _ => PlainResult.Combine(inputs[0], inputs[1], inputs[2], inputs[3], inputs[4], inputs[5], inputs[6]).ValidationResults
            };
            var expected = inputs.SelectMany(input => input.ValidationResults).ToArray();
            Expect(Samples.SameErrors(errors, expected));
        }
        var first = PlainResult.Combine(Result<int>.Failure(Samples.Error(1)), Result<int>.Failure(Samples.Error(2)));
        Expect(first.IsFailure && Samples.SameErrors([first.ValidationResult!], [Samples.Error(1)]));
    }
}

[Id(typeof(AC_COMBINE_003_Keep_Merged_Errors))]
public sealed class KeepMergedErrors : Contract<FEAT_COMBINE>,
    IVerifies<REQ_006_Aggregate_Validations>
{
    public override void Verify(ExecutionScope scope)
    {
        var merged = PlainResult.Combine(Result<int>.Failure(Samples.Error(1)), Result<string>.Failure(Samples.Error(2)));
        ValidationResult[] expected = [Samples.Error(1), Samples.Error(2)];
        Expect(Samples.SameErrors(merged.Map(pair => pair.Item1).ValidationResults, expected));
        Expect(Samples.SameErrors(merged.Bind(pair => Result<int>.Success(pair.Item1)).ValidationResults, expected));
        var seen = new List<IReadOnlyList<ValidationResult>>();
        _ = merged.Recover(errors => { seen.Add(errors); return (0, ""); });
        _ = merged.TapError(seen.Add);
        _ = merged.ValueOrElse(errors => { seen.Add(errors); return (0, ""); });
        Expect(seen.Count == 3 && seen.All(errors => Samples.SameErrors(errors, expected)));
    }
}

// ---- FromTry ----

[Id(typeof(AC_TRY_001_Return_The_Value))]
public sealed class ReturnTheValue<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_TRY>,
    IVerifies<REQ_007_Convert_Expected_Exceptions>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        Expect(PlainResult.FromTry<T, InvalidOperationException>(() => value) == Result<T, InvalidOperationException>.Success(value));
    }
}

[Id(typeof(AC_TRY_002_Catch_The_Expected_Exception))]
public sealed class CatchExpectedException<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_TRY>,
    IVerifies<REQ_007_Convert_Expected_Exceptions>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var thrown = new InvalidOperationException("boom");
        var failure = PlainResult.FromTry<T, InvalidOperationException>(() => throw thrown);
        Expect(failure.IsFailure && ReferenceEquals(failure.Error, thrown));
        // A subclass of the expected exception is expected too.
        var subclass = new ObjectDisposedException("gone");
        Expect(ReferenceEquals(PlainResult.FromTry<T, InvalidOperationException>(() => throw subclass).Error, subclass));
    }
}

[Id(typeof(AC_TRY_003_Let_Other_Exceptions_Through))]
public sealed class LetOtherExceptionsThrough<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_TRY>,
    IVerifies<REQ_007_Convert_Expected_Exceptions>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var thrown = new ArgumentException("unexpected");
        try
        {
            PlainResult.FromTry<T, InvalidOperationException>(() => throw thrown);
            Expect(false);
        }
        catch (ArgumentException caught)
        {
            Expect(ReferenceEquals(caught, thrown));
        }
    }
}

[Id(typeof(AC_TRY_004_Wrap_Asynchronously))]
public sealed class WrapAsynchronously<[Domain(typeof(int), typeof(string))] T> : Contract<FEAT_TRY>,
    IVerifies<REQ_007_Convert_Expected_Exceptions>, IVerifies<REQ_008_Keep_Async_Pipelines_Equivalent>
    where T : notnull
{
    public override void Verify(ExecutionScope scope)
    {
        var value = Samples.Of<T>();
        Expect(Samples.Wait(PlainResult.FromTryAsync<T, InvalidOperationException>(() => Task.FromResult(value))) ==
            Result<T, InvalidOperationException>.Success(value));
        var thrown = new InvalidOperationException("boom");
        Expect(ReferenceEquals(Samples.Wait(PlainResult.FromTryAsync<T, InvalidOperationException>(() => Task.FromException<T>(thrown))).Error, thrown));
        var other = new ArgumentException("unexpected");
        try
        {
            Samples.Wait(PlainResult.FromTryAsync<T, InvalidOperationException>(async () => { await Task.Yield(); throw other; }));
            Expect(false);
        }
        catch (ArgumentException caught)
        {
            Expect(ReferenceEquals(caught, other));
        }
    }
}
