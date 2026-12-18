import type { TypedResult } from "./typed-result.ts";

/**
 * A typed result that is still being computed, as C#'s Task<Result<T, E>>.
 * Its methods chain steps without awaiting each one, and await gives the
 * result. It never changes: every method returns a new pending result.
 */
export class PendingTypedResult<TResult, TError> implements PromiseLike<
  TypedResult<TResult, TError>
> {
  readonly #value: Promise<TypedResult<TResult, TError>>;

  constructor(value: Promise<TypedResult<TResult, TError>>) {
    this.#value = value;
  }

  /** RESULT:OP-MAP-TASK-TYPED */
  mapAsync<TOut>(
    mapper: (value: TResult) => TOut,
  ): PendingTypedResult<TOut, TError> {
    return this.#continue((result) => result.map(mapper));
  }

  /** RESULT:OP-MAP-TASK-ASYNC-TYPED */
  mapAwaitAsync<TOut>(
    mapper: (value: TResult) => Promise<TOut>,
  ): PendingTypedResult<TOut, TError> {
    return this.#continue((result) => result.mapAsync(mapper));
  }

  /** RESULT:OP-BIND-TASK-TYPED */
  bindAsync<TOut>(
    binder: (value: TResult) => TypedResult<TOut, TError>,
  ): PendingTypedResult<TOut, TError> {
    return this.#continue((result) => result.bind(binder));
  }

  /** RESULT:OP-BIND-TASK-ASYNC-TYPED */
  bindAwaitAsync<TOut>(
    binder: (value: TResult) => Promise<TypedResult<TOut, TError>>,
  ): PendingTypedResult<TOut, TError> {
    return this.#continue((result) => result.bindAsync(binder));
  }

  /** RESULT:OP-THEN-TASK-TYPED */
  thenAsync<TOut>(
    binder: (value: TResult) => TypedResult<TOut, TError>,
  ): PendingTypedResult<TOut, TError> {
    return this.bindAsync(binder);
  }

  /** RESULT:OP-RECOVER-TASK-TYPED */
  recoverAsync(
    recovery: (value: TError) => TResult,
  ): PendingTypedResult<TResult, TError> {
    return this.#continue((result) => result.recover(recovery));
  }

  /** RESULT:OP-TAP-TASK-TYPED */
  tapAsync(
    action: (value: TResult) => void,
  ): PendingTypedResult<TResult, TError> {
    return this.#continue((result) => result.tap(action));
  }

  /** RESULT:OP-TAP-ERROR-TASK-TYPED */
  tapErrorAsync(
    action: (value: TError) => void,
  ): PendingTypedResult<TResult, TError> {
    return this.#continue((result) => result.tapError(action));
  }

  /** RESULT:OP-MATCH-TASK-TYPED */
  async matchAsync<TMatch>(
    onSuccess: (value: TResult) => TMatch,
    onFailure: (value: TError) => TMatch,
  ): Promise<TMatch> {
    return (await this.#value).match(onSuccess, onFailure);
  }

  then<F, R>(
    onfulfilled?: (value: TypedResult<TResult, TError>) => F | PromiseLike<F>,
    onrejected?: (reason: unknown) => R | PromiseLike<R>,
  ): PromiseLike<F | R> {
    return this.#value.then(onfulfilled, onrejected);
  }

  /** The pending result of a step that runs on the awaited result. */
  #continue<TOut>(
    step: (
      result: TypedResult<TResult, TError>,
    ) => TypedResult<TOut, TError> | PromiseLike<TypedResult<TOut, TError>>,
  ): PendingTypedResult<TOut, TError> {
    return new PendingTypedResult(this.#value.then(step));
  }
}
