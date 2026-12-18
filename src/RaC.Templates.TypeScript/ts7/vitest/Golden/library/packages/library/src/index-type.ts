export class Index<TKey> extends Map<TKey, Iterable<string>> {
  // The state goes here.

  static withComparer<TKey>(
    comparer: (value1: TKey, value2: TKey) => boolean,
  ): Index<TKey> {
    void comparer;
    throw new Error("Not yet implemented");
  }
}
