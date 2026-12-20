using System.ComponentModel.DataAnnotations;

namespace Result.PowerShell;

/// <summary>
/// A Task&lt;Result&lt;TResult&gt;&gt; with the extension methods that C# gives such a task, as methods: PowerShell
/// calls no extension method. Await gives the result, and GetAwaiter lets C# await it as the task.
/// </summary>
public sealed class PendingValidatedResult<TResult>(Task<Result<TResult>> value) where TResult : notnull
{
    /// <summary>Async pipeline: Map with a synchronous mapper.</summary>
    public PendingValidatedResult<TOut> MapAsync<TOut>(Func<TResult, TOut> mapper) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut>> Run() => (await value.ConfigureAwait(false)).Map(mapper);
    }

    /// <summary>Async pipeline: Map with an asynchronous mapper.</summary>
    public PendingValidatedResult<TOut> MapAsync<TOut>(Func<TResult, Task<TOut>> mapper) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut>> Run() => await (await value.ConfigureAwait(false)).MapAsync(mapper).Source.ConfigureAwait(false);
    }

    /// <summary>Async pipeline: Bind with a synchronous binder.</summary>
    public PendingValidatedResult<TOut> BindAsync<TOut>(Func<TResult, Result<TOut>> binder) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut>> Run() => (await value.ConfigureAwait(false)).Bind(binder);
    }

    /// <summary>Async pipeline: Bind with an asynchronous binder.</summary>
    public PendingValidatedResult<TOut> BindAsync<TOut>(Func<TResult, Task<Result<TOut>>> binder) where TOut : notnull
    {
        return new(Run());
        async Task<Result<TOut>> Run() => await (await value.ConfigureAwait(false)).BindAsync(binder).Source.ConfigureAwait(false);
    }

    /// <summary>Async pipeline: Then (alias for BindAsync with synchronous binder).</summary>
    public PendingValidatedResult<TOut> ThenAsync<TOut>(Func<TResult, Result<TOut>> binder) where TOut : notnull
        => BindAsync(binder);

    /// <summary>Async pipeline: Recover.</summary>
    public PendingValidatedResult<TResult> RecoverAsync(Func<IReadOnlyList<ValidationResult>, TResult> recovery)
    {
        return new(Run());
        async Task<Result<TResult>> Run() => (await value.ConfigureAwait(false)).Recover(recovery);
    }

    /// <summary>Async pipeline: Tap on success.</summary>
    public PendingValidatedResult<TResult> TapAsync(Action<TResult> action)
    {
        return new(Run());
        async Task<Result<TResult>> Run() => (await value.ConfigureAwait(false)).Tap(action);
    }

    /// <summary>Async pipeline: TapError on failure.</summary>
    public PendingValidatedResult<TResult> TapErrorAsync(Action<IReadOnlyList<ValidationResult>> action)
    {
        return new(Run());
        async Task<Result<TResult>> Run() => (await value.ConfigureAwait(false)).TapError(action);
    }

    /// <summary>Async pipeline: Match.</summary>
    public async Task<TMatch> MatchAsync<TMatch>(Func<TResult, TMatch> onSuccess, Func<IReadOnlyList<ValidationResult>, TMatch> onFailure)
        => (await value.ConfigureAwait(false)).Match(onSuccess, onFailure);

    /// <summary>Waits for the result. PowerShell has no await: this is its await.</summary>
    public Result<TResult> Await(CancellationToken token = default) => value.WaitAsync(token).GetAwaiter().GetResult();

    /// <summary>Lets C# await the pending result as the task that it holds.</summary>
    public System.Runtime.CompilerServices.TaskAwaiter<Result<TResult>> GetAwaiter() => value.GetAwaiter();

    /// <summary>The task that it holds, which this assembly awaits with ConfigureAwait(false).</summary>
    internal Task<Result<TResult>> Source => value;
}
