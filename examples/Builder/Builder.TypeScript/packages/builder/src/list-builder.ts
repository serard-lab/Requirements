import { AbstractBuilder } from "./abstract-builder.ts";
import { VisitedObjects } from "./visited-objects.ts";

/**
 * Builds a list from values and from builders of its items. The values come
 * first, in their order, then the built items. A builder added twice builds
 * once, and gives the same item twice.
 *
 * TypeScript erases type parameters, so the list takes the class of its item
 * builders, which addConfigured makes.
 */
export class ListBuilder<T, TBuilder extends AbstractBuilder<T>> {
  readonly #builderClass: new () => TBuilder;
  readonly #values: T[] = [];
  readonly #builders: TBuilder[] = [];

  constructor(builderClass: new () => TBuilder) {
    this.#builderClass = builderClass;
  }

  /** BUILDER:OP-LIST-BUILDER-ADD */
  add(value: T): this {
    this.#values.push(value);
    return this;
  }

  /** BUILDER:OP-LIST-BUILDER-ADD-CONFIGURED */
  addConfigured(configure: (value: TBuilder) => void): this {
    const builder = new this.#builderClass();
    configure(builder);
    return this.addBuilder(builder);
  }

  /** BUILDER:OP-LIST-BUILDER-ADD-BUILDER */
  addBuilder(builder: TBuilder): this {
    this.#builders.push(builder);
    return this;
  }

  /**
   * BUILDER:OP-LIST-BUILDER-BUILD
   * @throws {Error} When a builder fails.
   * @throws {ReferenceNotResolvedException} When a builder that the visited
   * objects hold is not built yet.
   */
  async buildAsync(
    visitedObjects: VisitedObjects,
    cancellationToken?: AbortSignal,
  ): Promise<T[]> {
    const items = [...this.#values];
    for (const builder of this.#builders) {
      const built = await builder.buildAsync(visitedObjects, cancellationToken);
      items.push(built.valueOrThrow().resolved());
    }
    return items;
  }
}
