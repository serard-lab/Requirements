/** Thrown when the object of a reference is read before the reference is resolved. */
export class ReferenceNotResolvedException extends Error {
  constructor(message: string) {
    super(message);
    this.name = "ReferenceNotResolvedException";
  }
}
