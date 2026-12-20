using System.ComponentModel.DataAnnotations;
using System.Management.Automation;

namespace Result.PowerShell;

/// <summary>Represents a valueless operation result: either success or failure.</summary>
/// <remarks>
/// <b>Thread safety:</b> instances are immutable after construction (all properties are <see langword="init"/>-only).
/// Safe to share and read concurrently from multiple threads.
/// </remarks>
public sealed record Result : IResult
{
    private Result() { }
    public bool IsSuccess { get; init; }
    public bool IsFailure => !IsSuccess;
    public static Result Success() => new() { IsSuccess = true };
    public static Result Failure() => new() { IsSuccess = false };

    public TMatch Match<TMatch>(Func<TMatch> onSuccess, Func<TMatch> onFailure)
        => IsSuccess ? onSuccess() : onFailure();

    public Task<TMatch> MatchAsync<TMatch>(Func<Task<TMatch>> onSuccess, Func<Task<TMatch>> onFailure)
        => IsSuccess ? onSuccess() : onFailure();

    // %% Combine %%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%

    /// <summary>
    /// Combines 2 results into a success tuple if all succeed,
    /// or into a failure carrying all validation errors otherwise.
    /// </summary>
    public static Result<(T1, T2)> Combine<T1, T2>(
        Result<T1> r1, Result<T2> r2)
        where T1 : notnull where T2 : notnull
    {
        if (r1.IsSuccess && r2.IsSuccess)
            return Result<(T1, T2)>.Success((r1.Value!, r2.Value!));
        return Result<(T1, T2)>.Failure(Merge(r1.ValidationResults, r2.ValidationResults));
    }

    /// <summary>Combines 3 results.</summary>
    public static Result<(T1, T2, T3)> Combine<T1, T2, T3>(
        Result<T1> r1, Result<T2> r2, Result<T3> r3)
        where T1 : notnull where T2 : notnull where T3 : notnull
    {
        if (r1.IsSuccess && r2.IsSuccess && r3.IsSuccess)
            return Result<(T1, T2, T3)>.Success((r1.Value!, r2.Value!, r3.Value!));
        return Result<(T1, T2, T3)>.Failure(Merge(r1.ValidationResults, r2.ValidationResults, r3.ValidationResults));
    }

    /// <summary>Combines 4 results.</summary>
    public static Result<(T1, T2, T3, T4)> Combine<T1, T2, T3, T4>(
        Result<T1> r1, Result<T2> r2, Result<T3> r3, Result<T4> r4)
        where T1 : notnull where T2 : notnull where T3 : notnull where T4 : notnull
    {
        if (r1.IsSuccess && r2.IsSuccess && r3.IsSuccess && r4.IsSuccess)
            return Result<(T1, T2, T3, T4)>.Success((r1.Value!, r2.Value!, r3.Value!, r4.Value!));
        return Result<(T1, T2, T3, T4)>.Failure(Merge(r1.ValidationResults, r2.ValidationResults, r3.ValidationResults, r4.ValidationResults));
    }

    /// <summary>Combines 5 results.</summary>
    public static Result<(T1, T2, T3, T4, T5)> Combine<T1, T2, T3, T4, T5>(
        Result<T1> r1, Result<T2> r2, Result<T3> r3, Result<T4> r4, Result<T5> r5)
        where T1 : notnull where T2 : notnull where T3 : notnull where T4 : notnull where T5 : notnull
    {
        if (r1.IsSuccess && r2.IsSuccess && r3.IsSuccess && r4.IsSuccess && r5.IsSuccess)
            return Result<(T1, T2, T3, T4, T5)>.Success((r1.Value!, r2.Value!, r3.Value!, r4.Value!, r5.Value!));
        return Result<(T1, T2, T3, T4, T5)>.Failure(Merge(r1.ValidationResults, r2.ValidationResults, r3.ValidationResults, r4.ValidationResults, r5.ValidationResults));
    }

    /// <summary>Combines 6 results.</summary>
    public static Result<(T1, T2, T3, T4, T5, T6)> Combine<T1, T2, T3, T4, T5, T6>(
        Result<T1> r1, Result<T2> r2, Result<T3> r3, Result<T4> r4, Result<T5> r5, Result<T6> r6)
        where T1 : notnull where T2 : notnull where T3 : notnull where T4 : notnull where T5 : notnull where T6 : notnull
    {
        if (r1.IsSuccess && r2.IsSuccess && r3.IsSuccess && r4.IsSuccess && r5.IsSuccess && r6.IsSuccess)
            return Result<(T1, T2, T3, T4, T5, T6)>.Success((r1.Value!, r2.Value!, r3.Value!, r4.Value!, r5.Value!, r6.Value!));
        return Result<(T1, T2, T3, T4, T5, T6)>.Failure(Merge(r1.ValidationResults, r2.ValidationResults, r3.ValidationResults, r4.ValidationResults, r5.ValidationResults, r6.ValidationResults));
    }

    /// <summary>Combines 7 results.</summary>
    public static Result<(T1, T2, T3, T4, T5, T6, T7)> Combine<T1, T2, T3, T4, T5, T6, T7>(
        Result<T1> r1, Result<T2> r2, Result<T3> r3, Result<T4> r4, Result<T5> r5, Result<T6> r6, Result<T7> r7)
        where T1 : notnull where T2 : notnull where T3 : notnull where T4 : notnull where T5 : notnull where T6 : notnull where T7 : notnull
    {
        if (r1.IsSuccess && r2.IsSuccess && r3.IsSuccess && r4.IsSuccess && r5.IsSuccess && r6.IsSuccess && r7.IsSuccess)
            return Result<(T1, T2, T3, T4, T5, T6, T7)>.Success((r1.Value!, r2.Value!, r3.Value!, r4.Value!, r5.Value!, r6.Value!, r7.Value!));
        return Result<(T1, T2, T3, T4, T5, T6, T7)>.Failure(Merge(r1.ValidationResults, r2.ValidationResults, r3.ValidationResults, r4.ValidationResults, r5.ValidationResults, r6.ValidationResults, r7.ValidationResults));
    }

    private static IReadOnlyList<ValidationResult> Merge(params IReadOnlyList<ValidationResult>[] lists)
    {
        var all = new List<ValidationResult>();
        foreach (var list in lists) all.AddRange(list);
        return all;
    }

    // %% FromTry %%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%

    /// <summary>
    /// Wraps a throwing function into a Result. Catches only TError exceptions;
    /// other exceptions propagate normally.
    /// </summary>
    public static Result<TResult, TError> FromTry<TResult, TError>(Func<TResult> factory)
        where TResult : notnull
        where TError : Exception
    {
        try { return Result<TResult, TError>.Success(factory()); }
        catch (Exception ex) when (Expected<TError>(ex) is { } error) { return Result<TResult, TError>.Failure(error); }
    }

    /// <summary>
    /// Async version of FromTry. Catches only TError exceptions;
    /// other exceptions propagate normally.
    /// </summary>
    public static async Task<Result<TResult, TError>> FromTryAsync<TResult, TError>(
        Func<Task<TResult>> factory)
        where TResult : notnull
        where TError : Exception
    {
        try { return Result<TResult, TError>.Success(await factory().ConfigureAwait(false)); }
        catch (Exception ex) when (Expected<TError>(ex) is { } error) { return Result<TResult, TError>.Failure(error); }
    }

    /// <summary>
    /// The exception of the expected type that a factory threw, or null. When a script block throws, PowerShell wraps
    /// what it threw in a RuntimeException of its own, so the exception is looked for inside the wrapper too.
    /// </summary>
    private static TError? Expected<TError>(Exception exception) where TError : Exception =>
        exception as TError ?? (exception is RuntimeException { InnerException: { } inner } ? Expected<TError>(inner) : null);
}
