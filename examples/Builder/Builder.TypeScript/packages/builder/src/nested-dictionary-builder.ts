import { AbstractBuilder } from "./abstract-builder.ts";
import { VisitedObjects } from "./visited-objects.ts";

/**
 * Builds a map from values and from builders of its values. The last entry of
 * a key wins, whatever its kind. A builder given for two keys builds once.
 *
 * TypeScript erases type parameters, so the map takes the class of its value
 * builders, which withConfigured makes.
 */
export class NestedDictionaryBuilder<
  TKey,
  TValue,
  TValueBuilder extends AbstractBuilder<TValue>,
> {
  readonly #valueBuilderClass: new () => TValueBuilder;
  readonly #entries = new Map<
    TKey,
    { value: TValue } | { builder: TValueBuilder }
  >();

  constructor(valueBuilderClass: new () => TValueBuilder) {
    this.#valueBuilderClass = valueBuilderClass;
  }

  /** BUILDER:OP-NESTED-DICTIONARY-WITH */
  with_(key: TKey, value: TValue): this {
    this.#entries.delete(key);
    this.#entries.set(key, { value });
    return this;
  }

  /** BUILDER:OP-NESTED-DICTIONARY-WITH-CONFIGURED */
  withConfigured(
    key: TKey,
    configure: (value: TValueBuilder) => TValueBuilder,
  ): this {
    return this.withBuilder(key, configure(new this.#valueBuilderClass()));
  }

  /** BUILDER:OP-NESTED-DICTIONARY-WITH-BUILDER */
  withBuilder(key: TKey, builder: TValueBuilder): this {
    this.#entries.delete(key);
    this.#entries.set(key, { builder });
    return this;
  }

  /**
   * BUILDER:OP-NESTED-DICTIONARY-BUILD
   * @throws {Error} When a builder fails.
   * @throws {ReferenceNotResolvedException} When a builder that the visited
   * objects hold is not built yet.
   */
  async buildAsync(
    visitedObjects: VisitedObjects,
    cancellationToken?: AbortSignal,
  ): Promise<Map<TKey, TValue>> {
    const built = new Map<TKey, TValue>();
    for (const [key, entry] of this.#entries) {
      if ("value" in entry) {
        built.set(key, entry.value);
      } else {
        const result = await entry.builder.buildAsync(
          visitedObjects,
          cancellationToken,
        );
        built.set(key, result.valueOrThrow().resolved());
      }
    }
    return built;
  }
}
