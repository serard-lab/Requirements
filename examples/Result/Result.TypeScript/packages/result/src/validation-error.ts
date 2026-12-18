/**
 * Why a value is not valid: a message, and the members that it concerns. It
 * stands for the ValidationResult of .NET's DataAnnotations, which the C#
 * product uses. It never changes once made: it keeps its own copy of the
 * member names.
 */
export class ValidationError {
  readonly errorMessage: string | undefined;
  readonly memberNames: readonly string[];

  constructor(
    errorMessage: string | undefined,
    memberNames: Iterable<string> = [],
  ) {
    this.errorMessage = errorMessage;
    this.memberNames = Object.freeze([...memberNames]);
  }

  /** Whether another error has the same message and members, in order. */
  equals(other: ValidationError): boolean {
    return (
      this.errorMessage === other.errorMessage &&
      this.memberNames.length === other.memberNames.length &&
      this.memberNames.every((name, index) => name === other.memberNames[index])
    );
  }

  toString(): string {
    return `${this.errorMessage ?? ""} (${this.memberNames.join(", ")})`;
  }
}
