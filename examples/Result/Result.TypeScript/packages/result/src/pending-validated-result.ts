import type { ValidatedResult } from "./validated-result.ts";
import type { ValidationError } from "./validation-error.ts";

/**
 * A validated result that is still being computed, as C#'s Task<Result<T>>.
 * Its methods chain steps without awaiting each one, and await gives the
 * result. It never changes: every method returns a new pending result.
 */
export class PendingValidatedResult<TResult> implements PromiseLike<
  ValidatedResult<TResult>
> {
  readonly #value: Promise<ValidatedResult<TResult>>;

  constructor(value: Promise<ValidatedResult<TResult>>) {
    this.#value = value;
  }

  /** RESULT:OP-MAP-TASK */
  mapAsync<TOut>(
    mapper: (value: TResult) => TOut,
  ): PendingValidatedResult<TOut> {
    return this.#continue((result) => result.map(mapper));
  }

  /** RESULT:OP-MAP-TASK-ASYNC */
  mapAwaitAsync<TOut>(
    mapper: (value: TResult) => Promise<TOut>,
  ): PendingValidatedResult<TOut> {
    return this.#continue((result) => result.mapAsync(mapper));
  }

  /** RESULT:OP-BIND-TASK */
  bindAsync<TOut>(
    binder: (value: TResult) => ValidatedResult<TOut>,
  ): PendingValidatedResult<TOut> {
    return this.#continue((result) => result.bind(binder));
  }

  /** RESULT:OP-BIND-TASK-ASYNC */
  bindAwaitAsync<TOut>(
    binder: (value: TResult) => Promise<ValidatedResult<TOut>>,
  ): PendingValidatedResult<TOut> {
    return this.#continue((result) => result.bindAsync(binder));
  }

  /** RESULT:OP-THEN-TASK */
  thenAsync<TOut>(
    binder: (value: TResult) => ValidatedResult<TOut>,
  ): PendingValidatedResult<TOut> {
    return this.bindAsync(binder);
  }

  /** RESULT:OP-RECOVER-TASK */
  recoverAsync(
    recovery: (value: readonly ValidationError[]) => TResult,
  ): PendingValidatedResult<TResult> {
    return this.#continue((result) => result.recover(recovery));
  }

  /** RESULT:OP-TAP-TASK */
  tapAsync(action: (value: TResult) => void): PendingValidatedResult<TResult> {
    return this.#continue((result) => result.tap(action));
  }

  /** RESULT:OP-TAP-ERROR-TASK */
  tapErrorAsync(
    action: (value: readonly ValidationError[]) => void,
  ): PendingValidatedResult<TResult> {
    return this.#continue((result) => result.tapError(action));
  }

  /** RESULT:OP-MATCH-TASK */
  async matchAsync<TMatch>(
    onSuccess: (value: TResult) => TMatch,
    onFailure: (value: readonly ValidationError[]) => TMatch,
  ): Promise<TMatch> {
    return (await this.#value).match(onSuccess, onFailure);
  }

  then<F, R>(
    onfulfilled?: (value: ValidatedResult<TResult>) => F | PromiseLike<F>,
    onrejected?: (reason: unknown) => R | PromiseLike<R>,
  ): PromiseLike<F | R> {
    return this.#value.then(onfulfilled, onrejected);
  }

  /** The pending result of a step that runs on the awaited result. */
  #continue<TOut>(
    step: (
      result: ValidatedResult<TResult>,
    ) => ValidatedResult<TOut> | PromiseLike<ValidatedResult<TOut>>,
  ): PendingValidatedResult<TOut> {
    return new PendingValidatedResult(this.#value.then(step));
  }
}
