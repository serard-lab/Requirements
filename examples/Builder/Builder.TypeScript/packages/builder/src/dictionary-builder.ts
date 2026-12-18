/** Collects the entries of a map: the last value of a key wins. */
export class DictionaryBuilder<TKey, TValue> {
  readonly #entries = new Map<TKey, TValue>();

  /** BUILDER:OP-DICTIONARY-WITH */
  with_(key: TKey, value: TValue): this {
    this.#entries.set(key, value);
    return this;
  }

  /** BUILDER:OP-DICTIONARY-BUILD */
  build(): Map<TKey, TValue> {
    return new Map(this.#entries);
  }
}
