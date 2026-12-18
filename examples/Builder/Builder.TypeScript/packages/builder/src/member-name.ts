/**
 * A member that a validation error is about: its name, and the class that
 * declares it. Two member names are equal when both are: see equals.
 */
export class MemberName {
  readonly name: string;
  readonly declaringType: abstract new (...args: never[]) => unknown;

  constructor(
    name: string,
    declaringType: abstract new (...args: never[]) => unknown,
  ) {
    this.name = name;
    this.declaringType = declaringType;
  }

  /** Whether another member name has the same name and the same class, as C#'s records compare. */
  equals(other: unknown): boolean {
    return (
      other instanceof MemberName &&
      other.name === this.name &&
      other.declaringType === this.declaringType
    );
  }

  /**
   * The class and the name, as Product.name. C# writes the full name of the
   * class; TypeScript has no namespaces, so the class's own name stands for it.
   */
  toString(): string {
    return `${this.declaringType.name}.${this.name}`;
  }
}
