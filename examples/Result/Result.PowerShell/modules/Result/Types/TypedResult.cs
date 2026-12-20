namespace Result.PowerShell;

/// <summary>
/// Represents the outcome of an operation: either a success value of type <typeparamref name="TResult"/>,
/// or an error of type <typeparamref name="TError"/>.
/// </summary>
/// <typeparam name="TResult">The type of the success value. Must be non-null.</typeparam>
/// <typeparam name="TError">The type of the error. Must be non-null.</typeparam>
/// <remarks>
/// <b>Thread safety:</b> instances are immutable after construction (all properties are <see langword="init"/>-only).
/// Safe to share and read concurrently from multiple threads.
/// Thread safety of the contained values depends on <typeparamref name="TResult"/> and <typeparamref name="TError"/>.
/// </remarks>
public sealed record Result<TResult, TError> : IResult
    where TResult : notnull
    where TError : notnull
{
    private Result() { }
    public bool IsSuccess { get; init; }
    public bool IsFailure => !IsSuccess;
    public TResult? Value { get; init; } = default!;
    public TError? Error { get; init; } = default!;

    public TResult ValueOrThrow()
    {
        if (IsFailure)
            throw new InvalidOperationException($"Cannot get value from a failed result: {Error}");
        return Value!;
    }

    public static Result<TResult, TError> Success(TResult value) =>
        new() { IsSuccess = true, Value = value };

    public static Result<TResult, TError> Failure(TError error) =>
        new() { IsSuccess = false, Error = error };

    public TMatch Match<TMatch>(Func<TResult, TMatch> onSuccess, Func<TError, TMatch> onFailure)
        => IsSuccess ? onSuccess(Value!) : onFailure(Error!);

    public Task<TMatch> MatchAsync<TMatch>(Func<TResult, Task<TMatch>> onSuccess, Func<TError, Task<TMatch>> onFailure)
        => IsSuccess ? onSuccess(Value!) : onFailure(Error!);

    // %% The extension methods of Result<TResult, TError>, as methods %%%%%%%%%

    /// <summary>Transforms the success value. Propagates failure unchanged.</summary>
    public Result<TOut, TError> Map<TOut>(Func<TResult, TOut> mapper) where TOut : notnull
        => IsSuccess
            ? Result<TOut, TError>.Success(mapper(Value!))
            : Result<TOut, TError>.Failure(Error!);

    /// <summary>Chains Result-returning functions. Propagates failure unchanged.</summary>
    public Result<TOut, TError> Bind<TOut>(Func<TResult, Result<TOut, TError>> binder) where TOut : notnull
        => IsSuccess
            ? binder(Value!)
            : Result<TOut, TError>.Failure(Error!);

    /// <summary>Alias for Bind.</summary>
    public Result<TOut, TError> Then<TOut>(Func<TResult, Result<TOut, TError>> binder) where TOut : notnull
        => Bind(binder);

    /// <summary>Async version of Map for Result&lt;TResult, TError&gt;.</summary>
    public PendingTypedResult<TOut, TError> MapAsync<TOut>(Func<TResult, Task<TOut>> mapper) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut, TError>> Run() => IsSuccess
            ? Result<TOut, TError>.Success(await mapper(Value!).ConfigureAwait(false))
            : Result<TOut, TError>.Failure(Error!);
    }

    /// <summary>Async version of Bind for Result&lt;TResult, TError&gt;.</summary>
    public PendingTypedResult<TOut, TError> BindAsync<TOut>(Func<TResult, Task<Result<TOut, TError>>> binder) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut, TError>> Run() => IsSuccess
            ? await binder(Value!).ConfigureAwait(false)
            : Result<TOut, TError>.Failure(Error!);
    }

    /// <summary>Async alias for BindAsync.</summary>
    public PendingTypedResult<TOut, TError> ThenAsync<TOut>(Func<TResult, Task<Result<TOut, TError>>> binder) where TOut : notnull
        => BindAsync(binder);

    /// <summary>Recovers from failure by computing a fallback success value.</summary>
    public Result<TResult, TError> Recover(Func<TError, TResult> recovery)
        => IsFailure
            ? Success(recovery(Error!))
            : this;

    /// <summary>Async version of Recover for Result&lt;TResult, TError&gt;.</summary>
    public PendingTypedResult<TResult, TError> RecoverAsync(Func<TError, Task<TResult>> recovery)
    {
        return new(Run());
        async Task<Result<TResult, TError>> Run() => IsFailure
            ? Success(await recovery(Error!).ConfigureAwait(false))
            : this;
    }

    /// <summary>Executes a side effect on success without transforming the result.</summary>
    public Result<TResult, TError> Tap(Action<TResult> action)
    {
        if (IsSuccess) action(Value!);
        return this;
    }

    /// <summary>Async side effect on success without transforming the result.</summary>
    public PendingTypedResult<TResult, TError> TapAsync(Func<TResult, Task> action)
    {
        return new(Run());
        async Task<Result<TResult, TError>> Run()
        {
            if (IsSuccess) await action(Value!).ConfigureAwait(false);
            return this;
        }
    }

    /// <summary>Executes a side effect on failure without transforming the result.</summary>
    public Result<TResult, TError> TapError(Action<TError> action)
    {
        if (IsFailure) action(Error!);
        return this;
    }

    /// <summary>Async side effect on failure without transforming the result.</summary>
    public PendingTypedResult<TResult, TError> TapErrorAsync(Func<TError, Task> action)
    {
        return new(Run());
        async Task<Result<TResult, TError>> Run()
        {
            if (IsFailure) await action(Error!).ConfigureAwait(false);
            return this;
        }
    }

    /// <summary>Returns the success value, or the specified fallback on failure.</summary>
    public TResult ValueOrDefault(TResult fallback)
        => IsSuccess ? Value! : fallback;

    /// <summary>Returns the success value, or a lazily computed fallback that receives the error.</summary>
    public TResult ValueOrElse(Func<TError, TResult> fallback)
        => IsSuccess ? Value! : fallback(Error!);
}
