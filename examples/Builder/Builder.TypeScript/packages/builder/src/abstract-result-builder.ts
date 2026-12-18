import { TypedResult, type ValidatedResult } from "@rac-local/result";

import { AbstractBuilder } from "./abstract-builder.ts";
import type { IResultBuilder } from "./i-result-builder.ts";
import { Reference } from "./reference.ts";
import { ValidationResult } from "./validation-result.ts";

/**
 * A builder in typed mode: its build gives the object, or an error of the
 * class that it declares. A subclass makes the error from the validation, and
 * makes the object.
 */
export abstract class AbstractResultBuilder<TClass, TException extends Error>
  extends AbstractBuilder<TClass>
  implements IResultBuilder<TClass, TException>
{
  /**
   * BUILDER:OP-BUILD-TYPED
   *
   * Validates, then makes the object. A failed validation gives the error that
   * typedBuildException makes.
   */
  async buildResultAsync(
    cancellationToken?: AbortSignal,
  ): Promise<TypedResult<TClass, TException>> {
    const validationResult = await this.validateAsync(cancellationToken);
    if (AbstractBuilder.hasValidationErrors(validationResult)) {
      return TypedResult.failure(this.typedBuildException(validationResult));
    }
    return this.instantiateAsync(cancellationToken);
  }

  /** The typed error, which both modes share. C# seals this method. */
  protected override buildException(
    validationResult: ValidatedResult<ValidationResult>,
  ): Error {
    return this.typedBuildException(validationResult);
  }

  protected abstract typedBuildException(
    validationResult: ValidatedResult<ValidationResult>,
  ): TException;

  protected abstract instantiateAsync(
    cancellationToken?: AbortSignal,
  ): Promise<TypedResult<TClass, TException>>;

  /**
   * The reference of the typed build, which C# declares and does not
   * implement either.
   * @throws {Error} Always.
   */
  resultReference(): Reference<TypedResult<TClass, TException>> {
    throw new Error("The reference of a typed build is not implemented.");
  }
}
