import { hash, same } from "./equality.ts";
import type { IResult } from "./i-result.ts";
import { PendingTypedResult } from "./pending-typed-result.ts";

/**
 * A success with a value, or a failure with one error of a type that the
 * caller chooses. It never changes once made: every method returns a new
 * result. Two results with the same state and the same value or error are
 * equal: see equals and hashCode.
 *
 * C#'s Then is then_ here: an object with a then method is a thenable, which
 * await and Promise.resolve would call.
 */
export class TypedResult<TResult, TError> implements IResult {
  readonly #isSuccess: boolean;
  readonly #value: TResult | undefined;
  readonly #error: TError | undefined;

  private constructor(
    isSuccess: boolean,
    value: TResult | undefined,
    error: TError | undefined,
  ) {
    this.#isSuccess = isSuccess;
    this.#value = value;
    this.#error = error;
  }

  get isSuccess(): boolean {
    return this.#isSuccess;
  }

  withIsSuccess(isSuccess: boolean): TypedResult<TResult, TError> {
    return new TypedResult(isSuccess, this.#value, this.#error);
  }

  get isFailure(): boolean {
    return !this.#isSuccess;
  }

  get value(): TResult | undefined {
    return this.#value;
  }

  withValue(value: TResult | undefined): TypedResult<TResult, TError> {
    return new TypedResult(this.#isSuccess, value, this.#error);
  }

  get error(): TError | undefined {
    return this.#error;
  }

  withError(error: TError | undefined): TypedResult<TResult, TError> {
    return new TypedResult(this.#isSuccess, this.#value, error);
  }

  /**
   * RESULT:OP-VALUE-OR-THROW-TYPED
   * @throws {Error} On a failure, which has no value. The message shows the
   * error.
   */
  valueOrThrow(): TResult {
    if (!this.#isSuccess) {
      throw new Error(
        `Cannot get value from a failed result: ${String(this.#error)}`,
      );
    }
    return this.#value as TResult;
  }

  /** RESULT:OP-SUCCESS-TYPED */
  static success<TResult, TError>(
    value: TResult,
  ): TypedResult<TResult, TError> {
    return new TypedResult<TResult, TError>(true, value, undefined);
  }

  /** RESULT:OP-FAILURE-TYPED */
  static failure<TResult, TError>(error: TError): TypedResult<TResult, TError> {
    return new TypedResult<TResult, TError>(false, undefined, error);
  }

  /** RESULT:OP-MATCH-TYPED */
  match<TMatch>(
    onSuccess: (value: TResult) => TMatch,
    onFailure: (value: TError) => TMatch,
  ): TMatch {
    return this.#isSuccess
      ? onSuccess(this.#value as TResult)
      : onFailure(this.#error as TError);
  }

  /** RESULT:OP-MATCH-ASYNC-TYPED */
  async matchAsync<TMatch>(
    onSuccess: (value: TResult) => Promise<TMatch>,
    onFailure: (value: TError) => Promise<TMatch>,
  ): Promise<TMatch> {
    return this.match(onSuccess, onFailure);
  }

  /** RESULT:OP-MAP-TYPED */
  map<TOut>(mapper: (value: TResult) => TOut): TypedResult<TOut, TError> {
    return this.bind((value) => TypedResult.success(mapper(value)));
  }

  /** RESULT:OP-BIND-TYPED */
  bind<TOut>(
    binder: (value: TResult) => TypedResult<TOut, TError>,
  ): TypedResult<TOut, TError> {
    return this.match(binder, (error) => TypedResult.failure(error));
  }

  /** RESULT:OP-THEN-TYPED */
  then_<TOut>(
    binder: (value: TResult) => TypedResult<TOut, TError>,
  ): TypedResult<TOut, TError> {
    return this.bind(binder);
  }

  /** RESULT:OP-MAP-ASYNC-TYPED */
  mapAsync<TOut>(
    mapper: (value: TResult) => Promise<TOut>,
  ): PendingTypedResult<TOut, TError> {
    return this.bindAsync(async (value) =>
      TypedResult.success(await mapper(value)),
    );
  }

  /** RESULT:OP-BIND-ASYNC-TYPED */
  bindAsync<TOut>(
    binder: (value: TResult) => Promise<TypedResult<TOut, TError>>,
  ): PendingTypedResult<TOut, TError> {
    return new PendingTypedResult(
      this.matchAsync(binder, async (error) => TypedResult.failure(error)),
    );
  }

  /** RESULT:OP-THEN-ASYNC-TYPED */
  thenAsync<TOut>(
    binder: (value: TResult) => Promise<TypedResult<TOut, TError>>,
  ): PendingTypedResult<TOut, TError> {
    return this.bindAsync(binder);
  }

  /** RESULT:OP-RECOVER-TYPED */
  recover(recovery: (value: TError) => TResult): TypedResult<TResult, TError> {
    return this.#isSuccess
      ? this
      : TypedResult.success(recovery(this.#error as TError));
  }

  /** RESULT:OP-RECOVER-ASYNC-TYPED */
  recoverAsync(
    recovery: (value: TError) => Promise<TResult>,
  ): PendingTypedResult<TResult, TError> {
    return new PendingTypedResult(
      (async () =>
        this.#isSuccess
          ? this
          : TypedResult.success(await recovery(this.#error as TError)))(),
    );
  }

  /** RESULT:OP-TAP-TYPED */
  tap(action: (value: TResult) => void): TypedResult<TResult, TError> {
    if (this.#isSuccess) action(this.#value as TResult);
    return this;
  }

  /** RESULT:OP-TAP-ASYNC-TYPED */
  tapAsync(
    action: (value: TResult) => Promise<void>,
  ): PendingTypedResult<TResult, TError> {
    return new PendingTypedResult(
      (async () => {
        if (this.#isSuccess) await action(this.#value as TResult);
        return this;
      })(),
    );
  }

  /** RESULT:OP-TAP-ERROR-TYPED */
  tapError(action: (value: TError) => void): TypedResult<TResult, TError> {
    if (!this.#isSuccess) action(this.#error as TError);
    return this;
  }

  /** RESULT:OP-TAP-ERROR-ASYNC-TYPED */
  tapErrorAsync(
    action: (value: TError) => Promise<void>,
  ): PendingTypedResult<TResult, TError> {
    return new PendingTypedResult(
      (async () => {
        if (!this.#isSuccess) await action(this.#error as TError);
        return this;
      })(),
    );
  }

  /** RESULT:OP-VALUE-OR-DEFAULT-TYPED */
  valueOrDefault(fallback: TResult): TResult {
    return this.#isSuccess ? (this.#value as TResult) : fallback;
  }

  /** RESULT:OP-VALUE-OR-ELSE-TYPED */
  valueOrElse(fallback: (value: TError) => TResult): TResult {
    return this.match((value) => value, fallback);
  }

  /**
   * Whether another result has the same state, value and error, as C#'s
   * records compare. Values and errors compare by their equals method when they
   * have one, otherwise as Object.is compares them.
   */
  equals(other: unknown): boolean {
    return (
      other instanceof TypedResult &&
      this.#isSuccess === other.isSuccess &&
      same(this.#value, other.value) &&
      same(this.#error, other.error)
    );
  }

  /** A hash that equal results share, as C#'s GetHashCode. */
  hashCode(): number {
    return (
      (Math.imul(hash(this.#isSuccess), 31) +
        Math.imul(hash(this.#value), 17) +
        hash(this.#error)) |
      0
    );
  }
}
