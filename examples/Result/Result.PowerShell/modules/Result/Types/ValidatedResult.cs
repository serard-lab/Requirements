using System.ComponentModel.DataAnnotations;

namespace Result.PowerShell;

/// <summary>
/// Represents the outcome of an operation: either a success value of type <typeparamref name="TResult"/>,
/// or a collection of <see cref="ValidationResult"/> errors on failure.
/// </summary>
/// <typeparam name="TResult">The type of the success value. Must be non-null.</typeparam>
/// <remarks>
/// <b>Thread safety:</b> instances are immutable after construction (all properties are <see langword="init"/>-only).
/// <see cref="ValidationResults"/> always holds a defensive copy - safe to share and read concurrently.
/// Thread safety of the contained <typeparamref name="TResult"/> value depends on that type.
/// </remarks>
public sealed record Result<TResult> : IResult where TResult : notnull
{
    private Result() { }
    public bool IsSuccess { get; init; }
    public bool IsFailure => !IsSuccess;
    public TResult? Value { get; init; } = default!;

    /// <summary>All validation errors. Empty on success; one or more entries on failure.</summary>
    public IReadOnlyList<ValidationResult> ValidationResults { get; init; } = [];

    /// <summary>First validation error, or null on success. Backward-compatible with single-error Results.</summary>
    public ValidationResult? ValidationResult => ValidationResults.Count > 0 ? ValidationResults[0] : null;

    public TResult ValueOrThrow()
    {
        if (IsFailure)
            throw new InvalidOperationException("Cannot get value from a failed result.");
        return Value!;
    }

    public static Result<TResult> Success(TResult value) =>
        new() { IsSuccess = true, Value = value };

    /// <summary>
    /// Creates a failure result with a defensive copy of the ValidationResult
    /// to guarantee thread-safe immutability after construction.
    /// </summary>
    public static Result<TResult> Failure(ValidationResult validationResult) =>
        new()
        {
            IsSuccess = false,
            ValidationResults =
            [
                new ValidationResult(
                    validationResult.ErrorMessage,
                    validationResult.MemberNames.ToArray())
            ]
        };

    /// <summary>Creates a failure result carrying multiple validation errors (e.g. from Combine).</summary>
    internal static Result<TResult> Failure(IReadOnlyList<ValidationResult> errors)
    {
        if (errors.Count == 0)
            throw new ArgumentException("At least one validation error is required.", nameof(errors));
        return new() { IsSuccess = false, ValidationResults = [.. errors] };
    }

    public TMatch Match<TMatch>(Func<TResult, TMatch> onSuccess, Func<IReadOnlyList<ValidationResult>, TMatch> onFailure)
        => IsSuccess ? onSuccess(Value!) : onFailure(ValidationResults);

    public Task<TMatch> MatchAsync<TMatch>(Func<TResult, Task<TMatch>> onSuccess, Func<IReadOnlyList<ValidationResult>, Task<TMatch>> onFailure)
        => IsSuccess ? onSuccess(Value!) : onFailure(ValidationResults);

    // %% The extension methods of Result<TResult>, as methods %%%%%%%%%%%%%%%%%

    /// <summary>Transforms the success value. Propagates failure unchanged.</summary>
    public Result<TOut> Map<TOut>(Func<TResult, TOut> mapper) where TOut : notnull
        => IsSuccess
            ? Result<TOut>.Success(mapper(Value!))
            : Result<TOut>.Failure(ValidationResults);

    /// <summary>Chains Result-returning functions. Propagates failure unchanged.</summary>
    public Result<TOut> Bind<TOut>(Func<TResult, Result<TOut>> binder) where TOut : notnull
        => IsSuccess
            ? binder(Value!)
            : Result<TOut>.Failure(ValidationResults);

    /// <summary>Alias for Bind. Enables fluent chaining after Combine.</summary>
    public Result<TOut> Then<TOut>(Func<TResult, Result<TOut>> binder) where TOut : notnull
        => Bind(binder);

    /// <summary>Async version of Map for Result&lt;TResult&gt;.</summary>
    public PendingValidatedResult<TOut> MapAsync<TOut>(Func<TResult, Task<TOut>> mapper) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut>> Run() => IsSuccess
            ? Result<TOut>.Success(await mapper(Value!).ConfigureAwait(false))
            : Result<TOut>.Failure(ValidationResults);
    }

    /// <summary>Async version of Bind for Result&lt;TResult&gt;.</summary>
    public PendingValidatedResult<TOut> BindAsync<TOut>(Func<TResult, Task<Result<TOut>>> binder) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut>> Run() => IsSuccess
            ? await binder(Value!).ConfigureAwait(false)
            : Result<TOut>.Failure(ValidationResults);
    }

    /// <summary>Async alias for BindAsync.</summary>
    public PendingValidatedResult<TOut> ThenAsync<TOut>(Func<TResult, Task<Result<TOut>>> binder) where TOut : notnull
        => BindAsync(binder);

    /// <summary>Recovers from failure by computing a fallback success value from all errors.</summary>
    public Result<TResult> Recover(Func<IReadOnlyList<ValidationResult>, TResult> recovery)
        => IsFailure && ValidationResults.Count > 0
            ? Success(recovery(ValidationResults))
            : this;

    /// <summary>Async version of Recover for Result&lt;TResult&gt;.</summary>
    public PendingValidatedResult<TResult> RecoverAsync(Func<IReadOnlyList<ValidationResult>, Task<TResult>> recovery)
    {
        return new(Run());
        async Task<Result<TResult>> Run() => IsFailure && ValidationResults.Count > 0
            ? Success(await recovery(ValidationResults).ConfigureAwait(false))
            : this;
    }

    /// <summary>Executes a side effect on success without transforming the result.</summary>
    public Result<TResult> Tap(Action<TResult> action)
    {
        if (IsSuccess) action(Value!);
        return this;
    }

    /// <summary>Async side effect on success without transforming the result.</summary>
    public PendingValidatedResult<TResult> TapAsync(Func<TResult, Task> action)
    {
        return new(Run());
        async Task<Result<TResult>> Run()
        {
            if (IsSuccess) await action(Value!).ConfigureAwait(false);
            return this;
        }
    }

    /// <summary>Executes a side effect on failure without transforming the result.</summary>
    public Result<TResult> TapError(Action<IReadOnlyList<ValidationResult>> action)
    {
        if (IsFailure) action(ValidationResults);
        return this;
    }

    /// <summary>Async side effect on failure without transforming the result.</summary>
    public PendingValidatedResult<TResult> TapErrorAsync(Func<IReadOnlyList<ValidationResult>, Task> action)
    {
        return new(Run());
        async Task<Result<TResult>> Run()
        {
            if (IsFailure) await action(ValidationResults).ConfigureAwait(false);
            return this;
        }
    }

    /// <summary>Returns failure with a lazily computed error when the predicate fails on a success value.</summary>
    public Result<TResult> Ensure(Func<TResult, bool> predicate, Func<ValidationResult> errorFactory)
        => IsSuccess && !predicate(Value!)
            ? Failure(errorFactory())
            : this;

    /// <summary>Returns failure with a computed error when the predicate fails on a success value.</summary>
    public Result<TResult> Ensure(Func<TResult, bool> predicate, Func<TResult, ValidationResult> errorFactory)
        => IsSuccess && !predicate(Value!)
            ? Failure(errorFactory(Value!))
            : this;

    /// <summary>Returns the success value, or the specified fallback on failure.</summary>
    public TResult ValueOrDefault(TResult fallback)
        => IsSuccess ? Value! : fallback;

    /// <summary>Returns the success value, or a lazily computed fallback that receives all errors.</summary>
    public TResult ValueOrElse(Func<IReadOnlyList<ValidationResult>, TResult> fallback)
        => IsSuccess ? Value! : fallback(ValidationResults);
}
