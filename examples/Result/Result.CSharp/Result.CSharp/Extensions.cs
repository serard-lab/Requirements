using System.ComponentModel.DataAnnotations;

namespace Result.CSharp;

/// <summary>Extension methods for <see cref="Result"/>, <see cref="Result{TResult}"/>, and <see cref="Result{TResult, TError}"/>.</summary>
/// <remarks>
/// <b>Thread safety:</b> all methods are pure functions with no shared mutable state - safe to call concurrently.
/// </remarks>
public static class ResultExtensions
{
	// %% Result<TResult> %%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%

	/// <summary>Transforms the success value. Propagates failure unchanged.</summary>
	public static Result<TOut> Map<TResult, TOut>(
		this Result<TResult> result,
		Func<TResult, TOut> mapper)
		where TResult : notnull
		where TOut : notnull
		=> result.IsSuccess
			? Result<TOut>.Success(mapper(result.Value!))
			: Result<TOut>.Failure(result.ValidationResults);

	/// <summary>Chains Result-returning functions. Propagates failure unchanged.</summary>
	public static Result<TOut> Bind<TResult, TOut>(
		this Result<TResult> result,
		Func<TResult, Result<TOut>> binder)
		where TResult : notnull
		where TOut : notnull
		=> result.IsSuccess
			? binder(result.Value!)
			: Result<TOut>.Failure(result.ValidationResults);

	/// <summary>Alias for Bind. Enables fluent chaining after Combine.</summary>
	public static Result<TOut> Then<TResult, TOut>(
		this Result<TResult> result,
		Func<TResult, Result<TOut>> binder)
		where TResult : notnull
		where TOut : notnull
		=> result.Bind(binder);

	/// <summary>Async version of Map for Result&lt;TResult&gt;.</summary>
	public static async Task<Result<TOut>> MapAsync<TResult, TOut>(
		this Result<TResult> result,
		Func<TResult, Task<TOut>> mapper)
		where TResult : notnull
		where TOut : notnull
		=> result.IsSuccess
			? Result<TOut>.Success(await mapper(result.Value!).ConfigureAwait(false))
			: Result<TOut>.Failure(result.ValidationResults);

	/// <summary>Async version of Bind for Result&lt;TResult&gt;.</summary>
	public static async Task<Result<TOut>> BindAsync<TResult, TOut>(
		this Result<TResult> result,
		Func<TResult, Task<Result<TOut>>> binder)
		where TResult : notnull
		where TOut : notnull
		=> result.IsSuccess
			? await binder(result.Value!).ConfigureAwait(false)
			: Result<TOut>.Failure(result.ValidationResults);

	/// <summary>Async alias for BindAsync.</summary>
	public static Task<Result<TOut>> ThenAsync<TResult, TOut>(
		this Result<TResult> result,
		Func<TResult, Task<Result<TOut>>> binder)
		where TResult : notnull
		where TOut : notnull
		=> result.BindAsync(binder);

	/// <summary>Recovers from failure by computing a fallback success value from all errors.</summary>
	public static Result<TResult> Recover<TResult>(
		this Result<TResult> result,
		Func<IReadOnlyList<ValidationResult>, TResult> recovery)
		where TResult : notnull
		=> result.IsFailure && result.ValidationResults.Count > 0
			? Result<TResult>.Success(recovery(result.ValidationResults))
			: result;

	/// <summary>Async version of Recover for Result&lt;TResult&gt;.</summary>
	public static async Task<Result<TResult>> RecoverAsync<TResult>(
		this Result<TResult> result,
		Func<IReadOnlyList<ValidationResult>, Task<TResult>> recovery)
		where TResult : notnull
		=> result.IsFailure && result.ValidationResults.Count > 0
			? Result<TResult>.Success(await recovery(result.ValidationResults).ConfigureAwait(false))
			: result;

	/// <summary>Executes a side effect on success without transforming the result.</summary>
	public static Result<TResult> Tap<TResult>(
		this Result<TResult> result,
		Action<TResult> action)
		where TResult : notnull
	{
		if (result.IsSuccess) action(result.Value!);
		return result;
	}

	/// <summary>Async side effect on success without transforming the result.</summary>
	public static async Task<Result<TResult>> TapAsync<TResult>(
		this Result<TResult> result,
		Func<TResult, Task> action)
		where TResult : notnull
	{
		if (result.IsSuccess) await action(result.Value!).ConfigureAwait(false);
		return result;
	}

	/// <summary>Executes a side effect on failure without transforming the result.</summary>
	public static Result<TResult> TapError<TResult>(
		this Result<TResult> result,
		Action<IReadOnlyList<ValidationResult>> action)
		where TResult : notnull
	{
		if (result.IsFailure) action(result.ValidationResults);
		return result;
	}

	/// <summary>Async side effect on failure without transforming the result.</summary>
	public static async Task<Result<TResult>> TapErrorAsync<TResult>(
		this Result<TResult> result,
		Func<IReadOnlyList<ValidationResult>, Task> action)
		where TResult : notnull
	{
		if (result.IsFailure) await action(result.ValidationResults).ConfigureAwait(false);
		return result;
	}

	/// <summary>Returns failure with a lazily computed error when the predicate fails on a success value.</summary>
	public static Result<TResult> Ensure<TResult>(
		this Result<TResult> result,
		Func<TResult, bool> predicate,
		Func<ValidationResult> errorFactory)
		where TResult : notnull
		=> result.IsSuccess && !predicate(result.Value!)
			? Result<TResult>.Failure(errorFactory())
			: result;

	/// <summary>Returns failure with a computed error when the predicate fails on a success value.</summary>
	public static Result<TResult> Ensure<TResult>(
		this Result<TResult> result,
		Func<TResult, bool> predicate,
		Func<TResult, ValidationResult> errorFactory)
		where TResult : notnull
		=> result.IsSuccess && !predicate(result.Value!)
			? Result<TResult>.Failure(errorFactory(result.Value!))
			: result;

	/// <summary>Returns the success value, or the specified fallback on failure.</summary>
	public static TResult ValueOrDefault<TResult>(
		this Result<TResult> result,
		TResult fallback)
		where TResult : notnull
		=> result.IsSuccess ? result.Value! : fallback;

	/// <summary>Returns the success value, or a lazily computed fallback that receives all errors.</summary>
	public static TResult ValueOrElse<TResult>(
		this Result<TResult> result,
		Func<IReadOnlyList<ValidationResult>, TResult> fallback)
		where TResult : notnull
		=> result.IsSuccess ? result.Value! : fallback(result.ValidationResults);

	// %% Task<Result<TResult>> %%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%

	/// <summary>Async pipeline: Map with a synchronous mapper.</summary>
	public static async Task<Result<TOut>> MapAsync<TResult, TOut>(
		this Task<Result<TResult>> task,
		Func<TResult, TOut> mapper)
		where TResult : notnull
		where TOut : notnull
		=> (await task.ConfigureAwait(false)).Map(mapper);

	/// <summary>Async pipeline: Map with an asynchronous mapper.</summary>
	public static async Task<Result<TOut>> MapAsync<TResult, TOut>(
		this Task<Result<TResult>> task,
		Func<TResult, Task<TOut>> mapper)
		where TResult : notnull
		where TOut : notnull
		=> await (await task.ConfigureAwait(false)).MapAsync(mapper).ConfigureAwait(false);

	/// <summary>Async pipeline: Bind with a synchronous binder.</summary>
	public static async Task<Result<TOut>> BindAsync<TResult, TOut>(
		this Task<Result<TResult>> task,
		Func<TResult, Result<TOut>> binder)
		where TResult : notnull
		where TOut : notnull
		=> (await task.ConfigureAwait(false)).Bind(binder);

	/// <summary>Async pipeline: Bind with an asynchronous binder.</summary>
	public static async Task<Result<TOut>> BindAsync<TResult, TOut>(
		this Task<Result<TResult>> task,
		Func<TResult, Task<Result<TOut>>> binder)
		where TResult : notnull
		where TOut : notnull
		=> await (await task.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

	/// <summary>Async pipeline: Then (alias for BindAsync with synchronous binder).</summary>
	public static Task<Result<TOut>> ThenAsync<TResult, TOut>(
		this Task<Result<TResult>> task,
		Func<TResult, Result<TOut>> binder)
		where TResult : notnull
		where TOut : notnull
		=> task.BindAsync(binder);

	/// <summary>Async pipeline: Recover.</summary>
	public static async Task<Result<TResult>> RecoverAsync<TResult>(
		this Task<Result<TResult>> task,
		Func<IReadOnlyList<ValidationResult>, TResult> recovery)
		where TResult : notnull
		=> (await task.ConfigureAwait(false)).Recover(recovery);

	/// <summary>Async pipeline: Tap on success.</summary>
	public static async Task<Result<TResult>> TapAsync<TResult>(
		this Task<Result<TResult>> task,
		Action<TResult> action)
		where TResult : notnull
		=> (await task.ConfigureAwait(false)).Tap(action);

	/// <summary>Async pipeline: TapError on failure.</summary>
	public static async Task<Result<TResult>> TapErrorAsync<TResult>(
		this Task<Result<TResult>> task,
		Action<IReadOnlyList<ValidationResult>> action)
		where TResult : notnull
		=> (await task.ConfigureAwait(false)).TapError(action);

	/// <summary>Async pipeline: Match.</summary>
	public static async Task<TMatch> MatchAsync<TResult, TMatch>(
		this Task<Result<TResult>> task,
		Func<TResult, TMatch> onSuccess,
		Func<IReadOnlyList<ValidationResult>, TMatch> onFailure)
		where TResult : notnull
		=> (await task.ConfigureAwait(false)).Match(onSuccess, onFailure);

	// %% Result<TResult, TError> %%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%

	/// <summary>Transforms the success value. Propagates failure unchanged.</summary>
	public static Result<TOut, TError> Map<TResult, TOut, TError>(
		this Result<TResult, TError> result,
		Func<TResult, TOut> mapper)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> result.IsSuccess
			? Result<TOut, TError>.Success(mapper(result.Value!))
			: Result<TOut, TError>.Failure(result.Error!);

	/// <summary>Chains Result-returning functions. Propagates failure unchanged.</summary>
	public static Result<TOut, TError> Bind<TResult, TOut, TError>(
		this Result<TResult, TError> result,
		Func<TResult, Result<TOut, TError>> binder)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> result.IsSuccess
			? binder(result.Value!)
			: Result<TOut, TError>.Failure(result.Error!);

	/// <summary>Alias for Bind.</summary>
	public static Result<TOut, TError> Then<TResult, TOut, TError>(
		this Result<TResult, TError> result,
		Func<TResult, Result<TOut, TError>> binder)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> result.Bind(binder);

	/// <summary>Async version of Map for Result&lt;TResult, TError&gt;.</summary>
	public static async Task<Result<TOut, TError>> MapAsync<TResult, TOut, TError>(
		this Result<TResult, TError> result,
		Func<TResult, Task<TOut>> mapper)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> result.IsSuccess
			? Result<TOut, TError>.Success(await mapper(result.Value!).ConfigureAwait(false))
			: Result<TOut, TError>.Failure(result.Error!);

	/// <summary>Async version of Bind for Result&lt;TResult, TError&gt;.</summary>
	public static async Task<Result<TOut, TError>> BindAsync<TResult, TOut, TError>(
		this Result<TResult, TError> result,
		Func<TResult, Task<Result<TOut, TError>>> binder)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> result.IsSuccess
			? await binder(result.Value!).ConfigureAwait(false)
			: Result<TOut, TError>.Failure(result.Error!);

	/// <summary>Async alias for BindAsync.</summary>
	public static Task<Result<TOut, TError>> ThenAsync<TResult, TOut, TError>(
		this Result<TResult, TError> result,
		Func<TResult, Task<Result<TOut, TError>>> binder)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> result.BindAsync(binder);

	/// <summary>Recovers from failure by computing a fallback success value.</summary>
	public static Result<TResult, TError> Recover<TResult, TError>(
		this Result<TResult, TError> result,
		Func<TError, TResult> recovery)
		where TResult : notnull
		where TError : notnull
		=> result.IsFailure
			? Result<TResult, TError>.Success(recovery(result.Error!))
			: result;

	/// <summary>Async version of Recover for Result&lt;TResult, TError&gt;.</summary>
	public static async Task<Result<TResult, TError>> RecoverAsync<TResult, TError>(
		this Result<TResult, TError> result,
		Func<TError, Task<TResult>> recovery)
		where TResult : notnull
		where TError : notnull
		=> result.IsFailure
			? Result<TResult, TError>.Success(await recovery(result.Error!).ConfigureAwait(false))
			: result;

	/// <summary>Executes a side effect on success without transforming the result.</summary>
	public static Result<TResult, TError> Tap<TResult, TError>(
		this Result<TResult, TError> result,
		Action<TResult> action)
		where TResult : notnull
		where TError : notnull
	{
		if (result.IsSuccess) action(result.Value!);
		return result;
	}

	/// <summary>Async side effect on success without transforming the result.</summary>
	public static async Task<Result<TResult, TError>> TapAsync<TResult, TError>(
		this Result<TResult, TError> result,
		Func<TResult, Task> action)
		where TResult : notnull
		where TError : notnull
	{
		if (result.IsSuccess) await action(result.Value!).ConfigureAwait(false);
		return result;
	}

	/// <summary>Executes a side effect on failure without transforming the result.</summary>
	public static Result<TResult, TError> TapError<TResult, TError>(
		this Result<TResult, TError> result,
		Action<TError> action)
		where TResult : notnull
		where TError : notnull
	{
		if (result.IsFailure) action(result.Error!);
		return result;
	}

	/// <summary>Async side effect on failure without transforming the result.</summary>
	public static async Task<Result<TResult, TError>> TapErrorAsync<TResult, TError>(
		this Result<TResult, TError> result,
		Func<TError, Task> action)
		where TResult : notnull
		where TError : notnull
	{
		if (result.IsFailure) await action(result.Error!).ConfigureAwait(false);
		return result;
	}

	/// <summary>Returns the success value, or the specified fallback on failure.</summary>
	public static TResult ValueOrDefault<TResult, TError>(
		this Result<TResult, TError> result,
		TResult fallback)
		where TResult : notnull
		where TError : notnull
		=> result.IsSuccess ? result.Value! : fallback;

	/// <summary>Returns the success value, or a lazily computed fallback that receives the error.</summary>
	public static TResult ValueOrElse<TResult, TError>(
		this Result<TResult, TError> result,
		Func<TError, TResult> fallback)
		where TResult : notnull
		where TError : notnull
		=> result.IsSuccess ? result.Value! : fallback(result.Error!);

	// %% Task<Result<TResult, TError>> %%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%%

	/// <summary>Async pipeline: Map with a synchronous mapper.</summary>
	public static async Task<Result<TOut, TError>> MapAsync<TResult, TOut, TError>(
		this Task<Result<TResult, TError>> task,
		Func<TResult, TOut> mapper)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> (await task.ConfigureAwait(false)).Map(mapper);

	/// <summary>Async pipeline: Map with an asynchronous mapper.</summary>
	public static async Task<Result<TOut, TError>> MapAsync<TResult, TOut, TError>(
		this Task<Result<TResult, TError>> task,
		Func<TResult, Task<TOut>> mapper)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> await (await task.ConfigureAwait(false)).MapAsync(mapper).ConfigureAwait(false);

	/// <summary>Async pipeline: Bind with a synchronous binder.</summary>
	public static async Task<Result<TOut, TError>> BindAsync<TResult, TOut, TError>(
		this Task<Result<TResult, TError>> task,
		Func<TResult, Result<TOut, TError>> binder)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> (await task.ConfigureAwait(false)).Bind(binder);

	/// <summary>Async pipeline: Bind with an asynchronous binder.</summary>
	public static async Task<Result<TOut, TError>> BindAsync<TResult, TOut, TError>(
		this Task<Result<TResult, TError>> task,
		Func<TResult, Task<Result<TOut, TError>>> binder)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> await (await task.ConfigureAwait(false)).BindAsync(binder).ConfigureAwait(false);

	/// <summary>Async pipeline: Then.</summary>
	public static Task<Result<TOut, TError>> ThenAsync<TResult, TOut, TError>(
		this Task<Result<TResult, TError>> task,
		Func<TResult, Result<TOut, TError>> binder)
		where TResult : notnull
		where TOut : notnull
		where TError : notnull
		=> task.BindAsync(binder);

	/// <summary>Async pipeline: Recover.</summary>
	public static async Task<Result<TResult, TError>> RecoverAsync<TResult, TError>(
		this Task<Result<TResult, TError>> task,
		Func<TError, TResult> recovery)
		where TResult : notnull
		where TError : notnull
		=> (await task.ConfigureAwait(false)).Recover(recovery);

	/// <summary>Async pipeline: Tap on success.</summary>
	public static async Task<Result<TResult, TError>> TapAsync<TResult, TError>(
		this Task<Result<TResult, TError>> task,
		Action<TResult> action)
		where TResult : notnull
		where TError : notnull
		=> (await task.ConfigureAwait(false)).Tap(action);

	/// <summary>Async pipeline: TapError on failure.</summary>
	public static async Task<Result<TResult, TError>> TapErrorAsync<TResult, TError>(
		this Task<Result<TResult, TError>> task,
		Action<TError> action)
		where TResult : notnull
		where TError : notnull
		=> (await task.ConfigureAwait(false)).TapError(action);

	/// <summary>Async pipeline: Match.</summary>
	public static async Task<TMatch> MatchAsync<TResult, TError, TMatch>(
		this Task<Result<TResult, TError>> task,
		Func<TResult, TMatch> onSuccess,
		Func<TError, TMatch> onFailure)
		where TResult : notnull
		where TError : notnull
		=> (await task.ConfigureAwait(false)).Match(onSuccess, onFailure);
}