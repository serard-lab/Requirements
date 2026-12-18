import { ReferenceNotResolvedException } from "./reference-not-resolved-exception.ts";

/**
 * A handle on an object that may not exist yet: a builder hands it out before
 * it builds, and resolves it once, with the object it built. Other objects of a
 * graph keep the handle and read the object later.
 *
 * JavaScript runs a program on one thread, so a resolution never interleaves
 * with another: the first one wins, and the others throw.
 */
export class Reference<TClass> {
  #isResolved = false;
  #referenced: TClass | undefined;

  /** A resolved reference, as C#'s constructor with an object. */
  static withReference<TClass>(reference: TClass): Reference<TClass> {
    return new Reference<TClass>().resolve(reference);
  }

  get isResolved(): boolean {
    return this.#isResolved;
  }

  /** BUILDER:OP-REFERENCE-UNRESOLVED */
  static unresolved<TClass>(): Reference<TClass> {
    return new Reference<TClass>();
  }

  /** BUILDER:OP-REFERENCE-RESOLVED-TO */
  static resolvedTo<TClass>(reference: TClass): Reference<TClass> {
    return Reference.withReference(reference);
  }

  /**
   * BUILDER:OP-RESOLVE
   * @throws {TypeError} When the object is null or undefined.
   * @throws {Error} When the reference is already resolved.
   */
  resolve(referenced: TClass): Reference<TClass> {
    if (referenced === null || referenced === undefined) {
      throw new TypeError("referenced must not be null or undefined.");
    }
    if (this.#isResolved) throw new Error("Reference already resolved.");
    this.#referenced = referenced;
    this.#isResolved = true;
    return this;
  }

  /**
   * The object, or undefined when the reference is not resolved. C#'s
   * TryResolved returns it through an out parameter.
   */
  tryResolved(): TClass | undefined {
    return this.#isResolved ? this.#referenced : undefined;
  }

  /**
   * BUILDER:OP-RESOLVED
   * @throws {ReferenceNotResolvedException} When the reference is not resolved.
   */
  resolved(): TClass {
    if (!this.#isResolved) {
      throw new ReferenceNotResolvedException("Reference not resolved.");
    }
    return this.#referenced as TClass;
  }
}
