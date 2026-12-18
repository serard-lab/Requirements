import { ValidatedResult, ValidationError } from "@rac-local/result";

import type { IReferenceBuilder } from "./i-reference-builder.ts";
import { Reference } from "./reference.ts";
import { ValidationResult } from "./validation-result.ts";
import { VisitedObjects } from "./visited-objects.ts";

/**
 * A builder that validates, then makes its object once, and resolves its
 * reference with it. Concurrent builds wait for the first one and share its
 * reference. A subclass says how to validate and how to make the object.
 *
 * C#'s CancellationToken is an AbortSignal here: an aborted signal makes a
 * build that has not started reject with the signal's reason, as
 * signal.throwIfAborted() does.
 */
export abstract class AbstractBuilder<
  TClass,
> implements IReferenceBuilder<TClass> {
  readonly #reference = new Reference<TClass>();
  /** The end of the last build, which the next one waits for. */
  #lastBuild: Promise<unknown> = Promise.resolve();

  /** BUILDER:OP-REFERENCE */
  reference(): Reference<TClass> {
    return this.#reference;
  }

  /**
   * BUILDER:OP-BUILD
   *
   * A builder that the visited objects already hold, or whose reference is
   * resolved, returns its reference at once. Otherwise the build waits for
   * the builds before it, validates, then instantiates.
   */
  async buildAsync(
    visitedObjects?: VisitedObjects | undefined,
    cancellationToken?: AbortSignal,
  ): Promise<ValidatedResult<Reference<TClass>>> {
    const visited = visitedObjects ?? new VisitedObjects();
    if (visited.isVisited(this, this) || this.#reference.isResolved) {
      return ValidatedResult.success(this.#reference);
    }
    const release = await this.#lock(cancellationToken);
    try {
      if (this.#reference.isResolved)
        return ValidatedResult.success(this.#reference);
      const validationResult = await this.validateAsync(cancellationToken);
      if (AbstractBuilder.hasValidationErrors(validationResult)) {
        return ValidatedResult.failure(
          AbstractBuilder.toFailureValidationResult(validationResult),
        );
      }
      return await this.#instantiateAndResolve(visited, cancellationToken);
    } finally {
      release();
    }
  }

  /** Whether a validation failed, or holds errors. */
  protected static hasValidationErrors(
    validationResult: ValidatedResult<ValidationResult>,
  ): boolean {
    return (
      validationResult.isFailure || !validationResult.valueOrThrow().isSuccess
    );
  }

  /** The error of a failed validation, or the errors that it holds, as one error. */
  protected static toFailureValidationResult(
    validationResult: ValidatedResult<ValidationResult>,
  ): ValidationError {
    return validationResult.isFailure
      ? (validationResult.validationResult as ValidationError)
      : validationResult.valueOrThrow().toValidationError();
  }

  protected abstract buildException(
    validationResult: ValidatedResult<ValidationResult>,
  ): Error;

  /**
   * Makes the object. It returns the reference that it was given, resolved, or
   * another resolved reference, whose object the builder's reference takes.
   */
  protected abstract instantiate(
    reference: Reference<TClass>,
    visitedObjects: VisitedObjects,
    cancellationToken?: AbortSignal,
  ): Promise<ValidatedResult<Reference<TClass>>>;

  protected abstract validateAsync(
    cancellationToken?: AbortSignal,
  ): Promise<ValidatedResult<ValidationResult>>;

  async #instantiateAndResolve(
    visitedObjects: VisitedObjects,
    cancellationToken: AbortSignal | undefined,
  ): Promise<ValidatedResult<Reference<TClass>>> {
    const instantiated = await this.instantiate(
      this.#reference,
      visitedObjects,
      cancellationToken,
    );
    if (instantiated.isFailure) return instantiated;
    const built = instantiated.valueOrThrow();
    if (built === this.#reference) return instantiated;
    if (!built.isResolved) {
      return ValidatedResult.failure(
        new ValidationError(
          "Instantiate must return the provided reference or a resolved reference.",
        ),
      );
    }
    return ValidatedResult.success(this.#reference.resolve(built.resolved()));
  }

  /**
   * Waits for the builds before this one, and returns what ends this one. A
   * signal that aborts before the turn of this build rejects it.
   */
  async #lock(signal: AbortSignal | undefined): Promise<() => void> {
    signal?.throwIfAborted();
    const previous = this.#lastBuild;
    let release!: () => void;
    const done = new Promise<void>((resolve) => {
      release = resolve;
    });
    // The next build waits for this one, and for the one before if this one gives up its turn.
    this.#lastBuild = previous.then(() => done);
    if (signal === undefined) {
      await previous;
      return release;
    }
    let onAbort!: () => void;
    const aborted = new Promise<never>((_, reject) => {
      onAbort = () => reject(signal.reason);
      signal.addEventListener("abort", onAbort, { once: true });
    });
    try {
      await Promise.race([previous, aborted]);
      return release;
    } catch (reason) {
      release();
      throw reason;
    } finally {
      signal.removeEventListener("abort", onAbort);
    }
  }
}
