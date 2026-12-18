import type { IResult } from "./i-result.ts";
import { TypedResult } from "./typed-result.ts";
import { ValidatedResult } from "./validated-result.ts";
import type { ValidationError } from "./validation-error.ts";

/**
 * A success or a failure without a value. It also gathers the functions that
 * make results of the other kinds.
 *
 * There is one success and one failure, so results compare with ===, and a Set
 * holds each state once, as C#'s record equality does.
 */
export class Result implements IResult {
  static readonly #success = new Result(true);
  static readonly #failure = new Result(false);

  readonly #isSuccess: boolean;

  private constructor(isSuccess: boolean) {
    this.#isSuccess = isSuccess;
  }

  get isSuccess(): boolean {
    return this.#isSuccess;
  }

  withIsSuccess(isSuccess: boolean): Result {
    return isSuccess ? Result.#success : Result.#failure;
  }

  get isFailure(): boolean {
    return !this.#isSuccess;
  }

  /** RESULT:OP-SUCCESS */
  static success(): Result {
    return Result.#success;
  }

  /** RESULT:OP-FAILURE */
  static failure(): Result {
    return Result.#failure;
  }

  /** RESULT:OP-MATCH-PLAIN */
  match<TMatch>(onSuccess: () => TMatch, onFailure: () => TMatch): TMatch {
    return this.#isSuccess ? onSuccess() : onFailure();
  }

  /** RESULT:OP-MATCH-ASYNC-PLAIN */
  async matchAsync<TMatch>(
    onSuccess: () => Promise<TMatch>,
    onFailure: () => Promise<TMatch>,
  ): Promise<TMatch> {
    return this.match(onSuccess, onFailure);
  }

  /** RESULT:OP-COMBINE-2 */
  static combine2<T1, T2>(
    r1: ValidatedResult<T1>,
    r2: ValidatedResult<T2>,
  ): ValidatedResult<[T1, T2]> {
    return combine<[T1, T2]>([r1, r2]);
  }

  /** RESULT:OP-COMBINE-3 */
  static combine3<T1, T2, T3>(
    r1: ValidatedResult<T1>,
    r2: ValidatedResult<T2>,
    r3: ValidatedResult<T3>,
  ): ValidatedResult<[T1, T2, T3]> {
    return combine<[T1, T2, T3]>([r1, r2, r3]);
  }

  /** RESULT:OP-COMBINE-4 */
  static combine4<T1, T2, T3, T4>(
    r1: ValidatedResult<T1>,
    r2: ValidatedResult<T2>,
    r3: ValidatedResult<T3>,
    r4: ValidatedResult<T4>,
  ): ValidatedResult<[T1, T2, T3, T4]> {
    return combine<[T1, T2, T3, T4]>([r1, r2, r3, r4]);
  }

  /** RESULT:OP-COMBINE-5 */
  static combine5<T1, T2, T3, T4, T5>(
    r1: ValidatedResult<T1>,
    r2: ValidatedResult<T2>,
    r3: ValidatedResult<T3>,
    r4: ValidatedResult<T4>,
    r5: ValidatedResult<T5>,
  ): ValidatedResult<[T1, T2, T3, T4, T5]> {
    return combine<[T1, T2, T3, T4, T5]>([r1, r2, r3, r4, r5]);
  }

  /** RESULT:OP-COMBINE-6 */
  static combine6<T1, T2, T3, T4, T5, T6>(
    r1: ValidatedResult<T1>,
    r2: ValidatedResult<T2>,
    r3: ValidatedResult<T3>,
    r4: ValidatedResult<T4>,
    r5: ValidatedResult<T5>,
    r6: ValidatedResult<T6>,
  ): ValidatedResult<[T1, T2, T3, T4, T5, T6]> {
    return combine<[T1, T2, T3, T4, T5, T6]>([r1, r2, r3, r4, r5, r6]);
  }

  /** RESULT:OP-COMBINE-7 */
  static combine7<T1, T2, T3, T4, T5, T6, T7>(
    r1: ValidatedResult<T1>,
    r2: ValidatedResult<T2>,
    r3: ValidatedResult<T3>,
    r4: ValidatedResult<T4>,
    r5: ValidatedResult<T5>,
    r6: ValidatedResult<T6>,
    r7: ValidatedResult<T7>,
  ): ValidatedResult<[T1, T2, T3, T4, T5, T6, T7]> {
    return combine<[T1, T2, T3, T4, T5, T6, T7]>([r1, r2, r3, r4, r5, r6, r7]);
  }

  /**
   * RESULT:OP-FROM-TRY
   *
   * TypeScript erases type parameters, so the class of the expected error is
   * given as a value. An error of that class, or of a subclass, becomes a
   * failure; any other error goes on to the caller unchanged.
   */
  static fromTry<TResult, TError extends Error>(
    errorClass: abstract new (...args: never[]) => TError,
    factory: () => TResult,
  ): TypedResult<TResult, TError> {
    try {
      return TypedResult.success(factory());
    } catch (error) {
      return TypedResult.failure(expected(errorClass, error));
    }
  }

  /**
   * RESULT:OP-FROM-TRY-ASYNC
   *
   * As fromTry, for an error that the factory throws or that its promise
   * rejects with.
   */
  static async fromTryAsync<TResult, TError extends Error>(
    errorClass: abstract new (...args: never[]) => TError,
    factory: () => Promise<TResult>,
  ): Promise<TypedResult<TResult, TError>> {
    try {
      return TypedResult.success(await factory());
    } catch (error) {
      return TypedResult.failure(expected(errorClass, error));
    }
  }

  /** Whether another result has the same state. */
  equals(other: unknown): boolean {
    return other instanceof Result && other.isSuccess === this.#isSuccess;
  }
}

/**
 * A success with the values of every result when they all succeed, otherwise a
 * failure with the errors of every failed result, in order.
 */
const combine = <T extends unknown[]>(
  results: readonly ValidatedResult<unknown>[],
): ValidatedResult<T> => {
  if (results.every((result) => result.isSuccess)) {
    return ValidatedResult.success(results.map((result) => result.value) as T);
  }
  const errors: ValidationError[] = results.flatMap(
    (result) => result.validationResults,
  );
  return ValidatedResult.failures(errors);
};

/** The error, when it is of the expected class. Any other error goes on. */
const expected = <TError extends Error>(
  errorClass: abstract new (...args: never[]) => TError,
  error: unknown,
): TError => {
  if (error instanceof errorClass) return error;
  throw error;
};
