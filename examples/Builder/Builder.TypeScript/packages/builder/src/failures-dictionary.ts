import { MemberName } from "./member-name.ts";

/** Compares two member names: equal ones share an entry. */
type Comparer = (value1: MemberName, value2: MemberName) => boolean;

const byValue: Comparer = (value1, value2) => value1.equals(value2);

/**
 * The errors of a build, by member. A JavaScript Map compares its keys by
 * identity; this one compares member names with a comparer, by value unless
 * another is given, as C#'s Dictionary compares with an equality comparer.
 */
export class FailuresDictionary extends Map<MemberName, Error[]> {
  readonly #comparer: Comparer;

  constructor(
    entries?: Iterable<readonly [MemberName, Error[]]>,
    comparer: Comparer = byValue,
  ) {
    super();
    this.#comparer = comparer;
    for (const [key, value] of entries ?? []) this.set(key, value);
  }

  /** A dictionary with the entries of another. */
  static withDictionary(
    dictionary: Map<MemberName, Error[]>,
  ): FailuresDictionary {
    return new FailuresDictionary(dictionary);
  }

  /** An empty dictionary that compares member names with a comparer. */
  static withComparer(comparer: Comparer): FailuresDictionary {
    return new FailuresDictionary(undefined, comparer);
  }

  /** An empty dictionary. A JavaScript Map has no capacity, so the capacity is only a hint. */
  static withCapacity(capacity: number): FailuresDictionary {
    void capacity;
    return new FailuresDictionary();
  }

  static withDictionaryAndComparer(
    dictionary: Map<MemberName, Error[]>,
    comparer: Comparer,
  ): FailuresDictionary {
    return new FailuresDictionary(dictionary, comparer);
  }

  static withCapacityAndComparer(
    capacity: number,
    comparer: Comparer,
  ): FailuresDictionary {
    void capacity;
    return new FailuresDictionary(undefined, comparer);
  }

  override get(key: MemberName): Error[] | undefined {
    return super.get(this.#key(key));
  }

  override has(key: MemberName): boolean {
    return super.has(this.#key(key));
  }

  override set(key: MemberName, value: Error[]): this {
    return super.set(this.#key(key), value);
  }

  override delete(key: MemberName): boolean {
    return super.delete(this.#key(key));
  }

  /** The key of the dictionary that equals a member name, or the member name itself. */
  #key(key: MemberName): MemberName {
    // The base constructor sets no entry, so the comparer is there before the first call.
    for (const known of super.keys())
      if (this.#comparer(known, key)) return known;
    return key;
  }
}
