/** Thrown when an object that a build needs is not resolved. */
export class NotResolvedException extends Error {
  constructor(message: string) {
    super(message);
    this.name = "NotResolvedException";
  }
}
