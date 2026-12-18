import { ValidationError } from "@rac-local/result";

import { MemberName } from "./member-name.ts";

/**
 * The errors of a validation, by member. Each member keeps its errors in the
 * order they came in. A member without errors still makes the validation fail.
 */
export class ValidationResult {
  /** The members by class and by name, since equal member names are distinct objects. */
  readonly #errors = new Map<
    MemberName["declaringType"],
    Map<string, Error[]>
  >();

  get isSuccess(): boolean {
    return this.#errors.size === 0;
  }

  /**
   * BUILDER:OP-ADD-ERROR
   * @throws {TypeError} When the error is null or undefined.
   */
  addError(memberName: MemberName, exception: Error): void {
    if (exception === null || exception === undefined) {
      throw new TypeError("exception must not be null or undefined.");
    }
    this.#member(memberName).push(exception);
  }

  /**
   * BUILDER:OP-ADD-ERRORS
   *
   * Marks the member even when the list is empty. Null and undefined items are
   * skipped.
   * @throws {TypeError} When the list is null or undefined.
   */
  addErrors(memberName: MemberName, exceptions: Iterable<Error>): void {
    if (exceptions === null || exceptions === undefined) {
      throw new TypeError("exceptions must not be null or undefined.");
    }
    const errors = this.#member(memberName);
    for (const exception of exceptions) {
      if (exception !== null && exception !== undefined) errors.push(exception);
    }
  }

  /**
   * BUILDER:OP-ADD-ERROR-PAIRS
   * @throws {TypeError} When the list is null or undefined.
   */
  addErrorPairs(errors: Iterable<[MemberName, Error]>): void {
    if (errors === null || errors === undefined) {
      throw new TypeError("errors must not be null or undefined.");
    }
    for (const [memberName, exception] of errors)
      this.addError(memberName, exception);
  }

  /**
   * BUILDER:OP-TO-VALIDATION-ERROR
   *
   * One error with every message, joined with "; ", and every member, as
   * Class.name. Without a message, the message is "Validation failed.".
   */
  toValidationError(): ValidationError {
    const members: string[] = [];
    const messages: string[] = [];
    for (const [declaringType, names] of this.#errors) {
      for (const [name, errors] of names) {
        members.push(new MemberName(name, declaringType).toString());
        messages.push(...errors.map((error) => error.message));
      }
    }
    return new ValidationError(
      messages.length === 0 ? "Validation failed." : messages.join("; "),
      members,
    );
  }

  #member(memberName: MemberName): Error[] {
    let names = this.#errors.get(memberName.declaringType);
    if (names === undefined) {
      names = new Map();
      this.#errors.set(memberName.declaringType, names);
    }
    let errors = names.get(memberName.name);
    if (errors === undefined) {
      errors = [];
      names.set(memberName.name, errors);
    }
    return errors;
  }
}
