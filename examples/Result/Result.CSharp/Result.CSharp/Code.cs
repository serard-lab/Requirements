using System.ComponentModel.DataAnnotations;

namespace Result.CSharp;

/// <summary>Non-generic marker interface for all Result types.</summary>
/// <remarks>
/// <b>Thread safety:</b> all implementations in this assembly are immutable after construction
/// and safe to share across threads without synchronization.
/// </remarks>
public interface IResult
{
	bool IsSuccess { get; }
	bool IsFailure { get; }
}

/// <summary>Represents a valueless operation result: either success or failure.</summary>
/// <remarks>
/// <b>Thread safety:</b> instances are immutable after construction (all properties are <see langword="init"/>-only).
/// Safe to share and read concurrently from multiple threads.
/// </remarks>
public sealed record Result : IResult
{
	public bool IsSuccess { get; init; }
	public bool IsFailure => !IsSuccess;
	private Result() { }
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
		catch (TError ex) { return Result<TResult, TError>.Failure(ex); }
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
		catch (TError ex) { return Result<TResult, TError>.Failure(ex); }
	}
}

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
	public bool IsSuccess { get; init; }
	public bool IsFailure => !IsSuccess;
	public TResult? Value { get; init; } = default!;

	/// <summary>All validation errors. Empty on success; one or more entries on failure.</summary>
	public IReadOnlyList<ValidationResult> ValidationResults { get; init; } = [];

	/// <summary>First validation error, or null on success. Backward-compatible with single-error Results.</summary>
	public ValidationResult? ValidationResult => ValidationResults.Count > 0 ? ValidationResults[0] : null;

	private Result() { }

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
		return new() { IsSuccess = false, ValidationResults = [..errors] };
	}

	public TMatch Match<TMatch>(Func<TResult, TMatch> onSuccess, Func<IReadOnlyList<ValidationResult>, TMatch> onFailure)
		=> IsSuccess ? onSuccess(Value!) : onFailure(ValidationResults);

	public Task<TMatch> MatchAsync<TMatch>(Func<TResult, Task<TMatch>> onSuccess, Func<IReadOnlyList<ValidationResult>, Task<TMatch>> onFailure)
		=> IsSuccess ? onSuccess(Value!) : onFailure(ValidationResults);
}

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
	public bool IsSuccess { get; init; }
	public bool IsFailure => !IsSuccess;
	public TResult? Value { get; init; } = default!;
	public TError? Error { get; init; } = default!;

	private Result() { }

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
}