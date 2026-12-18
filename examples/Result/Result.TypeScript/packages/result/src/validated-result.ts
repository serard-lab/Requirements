import { same } from "./equality.ts";
import type { IResult } from "./i-result.ts";
import { PendingValidatedResult } from "./pending-validated-result.ts";
import { ValidationError } from "./validation-error.ts";

/**
 * A success with a value, or a failure with the validation errors that explain
 * it. It never changes once made: every method returns a new result.
 *
 * C#'s Then is then_ here: an object with a then method is a thenable, which
 * await and Promise.resolve would call.
 */
export class ValidatedResult<TResult> implements IResult {
  readonly #isSuccess: boolean;
  readonly #value: TResult | undefined;
  readonly #validationResults: readonly ValidationError[];

  private constructor(
    isSuccess: boolean,
    value: TResult | undefined,
    validationResults: readonly ValidationError[],
  ) {
    this.#isSuccess = isSuccess;
    this.#value = value;
    this.#validationResults = Object.freeze([...validationResults]);
  }

  get isSuccess(): boolean {
    return this.#isSuccess;
  }

  withIsSuccess(isSuccess: boolean): ValidatedResult<TResult> {
    return new ValidatedResult(isSuccess, this.#value, this.#validationResults);
  }

  get isFailure(): boolean {
    return !this.#isSuccess;
  }

  get value(): TResult | undefined {
    return this.#value;
  }

  withValue(value: TResult | undefined): ValidatedResult<TResult> {
    return new ValidatedResult(this.#isSuccess, value, this.#validationResults);
  }

  get validationResults(): readonly ValidationError[] {
    return this.#validationResults;
  }

  withValidationResults(
    validationResults: readonly ValidationError[],
  ): ValidatedResult<TResult> {
    return new ValidatedResult(this.#isSuccess, this.#value, validationResults);
  }

  /** The first error, if any. */
  get validationResult(): ValidationError | undefined {
    return this.#validationResults[0];
  }

  /**
   * RESULT:OP-VALUE-OR-THROW
   * @throws {Error} On a failure, which has no value.
   */
  valueOrThrow(): TResult {
    if (!this.#isSuccess)
      throw new Error("Cannot get value from a failed result.");
    return this.#value as TResult;
  }

  /** RESULT:OP-SUCCESS-VALIDATED */
  static success<TResult>(value: TResult): ValidatedResult<TResult> {
    return new ValidatedResult(true, value, []);
  }

  /** RESULT:OP-FAILURE-VALIDATED */
  static failure<TResult>(
    validationResult: ValidationError,
  ): ValidatedResult<TResult> {
    return new ValidatedResult<TResult>(false, undefined, [validationResult]);
  }

  /** RESULT:OP-MATCH */
  match<TMatch>(
    onSuccess: (value: TResult) => TMatch,
    onFailure: (value: readonly ValidationError[]) => TMatch,
  ): TMatch {
    return this.#isSuccess
      ? onSuccess(this.#value as TResult)
      : onFailure(this.#validationResults);
  }

  /** RESULT:OP-MATCH-ASYNC */
  async matchAsync<TMatch>(
    onSuccess: (value: TResult) => Promise<TMatch>,
    onFailure: (value: readonly ValidationError[]) => Promise<TMatch>,
  ): Promise<TMatch> {
    return this.match(onSuccess, onFailure);
  }

  /** RESULT:OP-MAP */
  map<TOut>(mapper: (value: TResult) => TOut): ValidatedResult<TOut> {
    return this.match(
      (value) => ValidatedResult.success(mapper(value)),
      () => this.#passOn<TOut>(),
    );
  }

  /** RESULT:OP-BIND */
  bind<TOut>(
    binder: (value: TResult) => ValidatedResult<TOut>,
  ): ValidatedResult<TOut> {
    return this.match(binder, () => this.#passOn<TOut>());
  }

  /** RESULT:OP-THEN */
  then_<TOut>(
    binder: (value: TResult) => ValidatedResult<TOut>,
  ): ValidatedResult<TOut> {
    return this.bind(binder);
  }

  /** RESULT:OP-MAP-ASYNC */
  mapAsync<TOut>(
    mapper: (value: TResult) => Promise<TOut>,
  ): PendingValidatedResult<TOut> {
    return this.bindAsync(async (value) =>
      ValidatedResult.success(await mapper(value)),
    );
  }

  /** RESULT:OP-BIND-ASYNC */
  bindAsync<TOut>(
    binder: (value: TResult) => Promise<ValidatedResult<TOut>>,
  ): PendingValidatedResult<TOut> {
    return new PendingValidatedResult(
      this.matchAsync(binder, async () => this.#passOn<TOut>()),
    );
  }

  /** RESULT:OP-THEN-ASYNC */
  thenAsync<TOut>(
    binder: (value: TResult) => Promise<ValidatedResult<TOut>>,
  ): PendingValidatedResult<TOut> {
    return this.bindAsync(binder);
  }

  /** RESULT:OP-RECOVER */
  recover(
    recovery: (value: readonly ValidationError[]) => TResult,
  ): ValidatedResult<TResult> {
    return this.#recoverable
      ? ValidatedResult.success(recovery(this.#validationResults))
      : this;
  }

  /** RESULT:OP-RECOVER-ASYNC */
  recoverAsync(
    recovery: (value: readonly ValidationError[]) => Promise<TResult>,
  ): PendingValidatedResult<TResult> {
    return new PendingValidatedResult(
      (async () =>
        this.#recoverable
          ? ValidatedResult.success(await recovery(this.#validationResults))
          : this)(),
    );
  }

  /** RESULT:OP-TAP */
  tap(action: (value: TResult) => void): ValidatedResult<TResult> {
    if (this.#isSuccess) action(this.#value as TResult);
    return this;
  }

  /** RESULT:OP-TAP-ASYNC */
  tapAsync(
    action: (value: TResult) => Promise<void>,
  ): PendingValidatedResult<TResult> {
    return new PendingValidatedResult(
      (async () => {
        if (this.#isSuccess) await action(this.#value as TResult);
        return this;
      })(),
    );
  }

  /** RESULT:OP-TAP-ERROR */
  tapError(
    action: (value: readonly ValidationError[]) => void,
  ): ValidatedResult<TResult> {
    if (!this.#isSuccess) action(this.#validationResults);
    return this;
  }

  /** RESULT:OP-TAP-ERROR-ASYNC */
  tapErrorAsync(
    action: (value: readonly ValidationError[]) => Promise<void>,
  ): PendingValidatedResult<TResult> {
    return new PendingValidatedResult(
      (async () => {
        if (!this.#isSuccess) await action(this.#validationResults);
        return this;
      })(),
    );
  }

  /** RESULT:OP-ENSURE */
  ensure(
    predicate: (value: TResult) => boolean,
    errorFactory: () => ValidationError,
  ): ValidatedResult<TResult> {
    return this.ensureFromValue(predicate, () => errorFactory());
  }

  /** RESULT:OP-ENSURE-FROM-VALUE */
  ensureFromValue(
    predicate: (value: TResult) => boolean,
    errorFactory: (value: TResult) => ValidationError,
  ): ValidatedResult<TResult> {
    if (!this.#isSuccess) return this;
    const value = this.#value as TResult;
    return predicate(value)
      ? this
      : ValidatedResult.failure(errorFactory(value));
  }

  /** RESULT:OP-VALUE-OR-DEFAULT */
  valueOrDefault(fallback: TResult): TResult {
    return this.#isSuccess ? (this.#value as TResult) : fallback;
  }

  /** RESULT:OP-VALUE-OR-ELSE */
  valueOrElse(
    fallback: (value: readonly ValidationError[]) => TResult,
  ): TResult {
    return this.match((value) => value, fallback);
  }

  /**
   * Whether another result has the same state, and the same value or the same
   * errors, as C#'s records compare.
   */
  equals(other: unknown): boolean {
    if (!(other instanceof ValidatedResult)) return false;
    const errors: readonly ValidationError[] = other.validationResults;
    return (
      this.#isSuccess === other.isSuccess &&
      same(this.#value, other.value) &&
      this.#validationResults.length === errors.length &&
      this.#validationResults.every((error, index) =>
        same(error, errors[index]),
      )
    );
  }

  /** Only a failure with errors recovers: a failure always says why. */
  get #recoverable(): boolean {
    return !this.#isSuccess && this.#validationResults.length > 0;
  }

  /** The failure of another type that a failure passes on, with its errors. */
  #passOn<TOut>(): ValidatedResult<TOut> {
    return new ValidatedResult<TOut>(false, undefined, this.#validationResults);
  }

  /**
   * A failure with several errors, as Result.combine makes them. C# keeps it
   * internal; a private constructor leaves TypeScript no such access.
   * @throws {Error} Without an error: a failure always says why.
   * @internal
   */
  static failures<TResult>(
    validationResults: readonly ValidationError[],
  ): ValidatedResult<TResult> {
    if (validationResults.length === 0) {
      throw new Error("At least one validation error is required.");
    }
    return new ValidatedResult<TResult>(false, undefined, validationResults);
  }
}
