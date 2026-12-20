namespace Result.PowerShell;

/// <summary>
/// A Task&lt;Result&lt;TResult, TError&gt;&gt; with the extension methods that C# gives such a task, as methods:
/// PowerShell calls no extension method. Await gives the result, and GetAwaiter lets C# await it as the task.
/// </summary>
public sealed class PendingTypedResult<TResult, TError>(Task<Result<TResult, TError>> value)
    where TResult : notnull
    where TError : notnull
{
    /// <summary>Async pipeline: Map with a synchronous mapper.</summary>
    public PendingTypedResult<TOut, TError> MapAsync<TOut>(Func<TResult, TOut> mapper) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut, TError>> Run() => (await value.ConfigureAwait(false)).Map(mapper);
    }

    /// <summary>Async pipeline: Map with an asynchronous mapper.</summary>
    public PendingTypedResult<TOut, TError> MapAsync<TOut>(Func<TResult, Task<TOut>> mapper) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut, TError>> Run() => await (await value.ConfigureAwait(false)).MapAsync(mapper).Source.ConfigureAwait(false);
    }

    /// <summary>Async pipeline: Bind with a synchronous binder.</summary>
    public PendingTypedResult<TOut, TError> BindAsync<TOut>(Func<TResult, Result<TOut, TError>> binder) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut, TError>> Run() => (await value.ConfigureAwait(false)).Bind(binder);
    }

    /// <summary>Async pipeline: Bind with an asynchronous binder.</summary>
    public PendingTypedResult<TOut, TError> BindAsync<TOut>(Func<TResult, Task<Result<TOut, TError>>> binder) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut, TError>> Run() => await (await value.ConfigureAwait(false)).BindAsync(binder).Source.ConfigureAwait(false);
    }

    /// <summary>Async pipeline: Then.</summary>
    public PendingTypedResult<TOut, TError> ThenAsync<TOut>(Func<TResult, Result<TOut, TError>> binder) where TOut : notnull
        => BindAsync(binder);

    /// <summary>Async pipeline: Recover.</summary>
    public PendingTypedResult<TResult, TError> RecoverAsync(Func<TError, TResult> recovery)
    {
        return new(Run());
        async Task<Result<TResult, TError>> Run() => (await value.ConfigureAwait(false)).Recover(recovery);
    }

    /// <summary>Async pipeline: Tap on success.</summary>
    public PendingTypedResult<TResult, TError> TapAsync(Action<TResult> action)
    {
        return new(Run());
        async Task<Result<TResult, TError>> Run() => (await value.ConfigureAwait(false)).Tap(action);
    }

    /// <summary>Async pipeline: TapError on failure.</summary>
    public PendingTypedResult<TResult, TError> TapErrorAsync(Action<TError> action)
    {
        return new(Run());
        async Task<Result<TResult, TError>> Run() => (await value.ConfigureAwait(false)).TapError(action);
    }

    /// <summary>Async pipeline: Match.</summary>
    public async Task<TMatch> MatchAsync<TMatch>(Func<TResult, TMatch> onSuccess, Func<TError, TMatch> onFailure)
        => (await value.ConfigureAwait(false)).Match(onSuccess, onFailure);

    /// <summary>Waits for the result. PowerShell has no await: this is its await.</summary>
    public Result<TResult, TError> Await(CancellationToken token = default) => value.WaitAsync(token).GetAwaiter().GetResult();

    /// <summary>Lets C# await the pending result as the task that it holds.</summary>
    public System.Runtime.CompilerServices.TaskAwaiter<Result<TResult, TError>> GetAwaiter() => value.GetAwaiter();

    /// <summary>The task that it holds, which this assembly awaits with ConfigureAwait(false).</summary>
    internal Task<Result<TResult, TError>> Source => value;
}
