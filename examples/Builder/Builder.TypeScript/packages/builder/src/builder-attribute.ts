/**
 * How the generator writes the builder of a class. C# puts it on the class as
 * an attribute; in TypeScript, the class's JSDoc carries it as a @builder tag,
 * which @rac-local/builder-gen reads:
 *
 *     /** @builder instantiation=ctor exception=InvalidOperation *\/
 *
 * instantiation is "init" (the default: a constructor without arguments, then
 * the properties), "ctor" (the constructor, with the properties in order),
 * "factory:<method>" (a static method, with the properties in order) or
 * "custom" (the builder is abstract, and a subclass makes the object).
 * exception names a class of errors: the builder is then typed, and fails with
 * an error of that class.
 */
export class BuilderAttribute {
  #exception: (abstract new (...args: never[]) => unknown) | undefined;
  #instantiation = "init";

  get exception(): (abstract new (...args: never[]) => unknown) | undefined {
    return this.#exception;
  }

  set exception(
    exception: (abstract new (...args: never[]) => unknown) | undefined,
  ) {
    this.#exception = exception;
  }

  get instantiation(): string {
    return this.#instantiation;
  }

  set instantiation(instantiation: string) {
    this.#instantiation = instantiation;
  }
}
