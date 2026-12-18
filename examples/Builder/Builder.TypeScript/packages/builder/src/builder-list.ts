import type { IReferenceBuilder } from "./i-reference-builder.ts";
import { ReferenceList } from "./reference-list.ts";

/**
 * A list of builders, each made and configured by new_. TypeScript erases
 * type parameters, so the list takes the class of its builders, which C#'s
 * new() constraint makes needless.
 */
export class BuilderList<
  TClass extends object,
  TBuilder extends IReferenceBuilder<TClass>,
> extends Array<TBuilder> {
  readonly #builderClass: new () => TBuilder;

  /** map, filter and the other methods that make a list make a plain array. */
  static override get [Symbol.species](): ArrayConstructor {
    return Array;
  }

  constructor(builderClass: new () => TBuilder) {
    super();
    this.#builderClass = builderClass;
  }

  /** BUILDER:OP-BUILDER-LIST-AS-REFERENCE-LIST */
  asReferenceList(): ReferenceList<TClass> {
    return ReferenceList.withReferences(
      this.map((builder) => builder.reference()),
    );
  }

  /** BUILDER:OP-BUILDER-LIST-NEW */
  new_(body: (value: TBuilder) => void): this {
    const builder = new this.#builderClass();
    body(builder);
    this.push(builder);
    return this;
  }
}
