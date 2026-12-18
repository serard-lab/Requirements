import type { IReferenceList } from "./i-reference-list.ts";
import { Reference } from "./reference.ts";

/**
 * A list of references, which reads as the list of their objects: enumeration
 * and queries skip the references that are not resolved yet, while indexes
 * count every reference. Items are found by identity.
 */
export class ReferenceList<
  TClass extends object,
> implements IReferenceList<TClass> {
  readonly #references: Reference<TClass>[] = [];

  /** A list that holds these references, as C#'s constructor with a list. */
  static withReferences<TClass extends object>(
    references: Iterable<Reference<TClass>>,
  ): ReferenceList<TClass> {
    const list = new ReferenceList<TClass>();
    for (const reference of references) list.addReference(reference);
    return list;
  }

  /** The objects of the resolved references. */
  get queryable(): Iterable<TClass> {
    return this.asEnumerable();
  }

  /** The number of references, resolved or not. */
  get count(): number {
    return this.#references.length;
  }

  get isReadOnly(): boolean {
    return false;
  }

  /**
   * The object of the reference at an index, as C#'s indexer.
   * @throws {RangeError} When no reference has the index.
   * @throws {ReferenceNotResolvedException} When the reference is not resolved.
   */
  item(index: number): TClass {
    return this.#at(index).resolved();
  }

  /**
   * Replaces the reference at an index with a reference to an object.
   * @throws {RangeError} When no reference has the index.
   */
  setItem(index: number, value: TClass): void {
    this.#at(index);
    this.#references[index] = Reference.resolvedTo(value);
  }

  /** BUILDER:OP-REFERENCE-LIST-AS-ENUMERABLE */
  asEnumerable(): Iterable<TClass> {
    return this.#resolved();
  }

  /** BUILDER:OP-REFERENCE-LIST-ADD-REFERENCE */
  addReference(reference: Reference<TClass>): void {
    this.#references.push(reference);
  }

  /** BUILDER:OP-REFERENCE-LIST-ADD */
  add(instance: TClass): void {
    this.addReference(Reference.resolvedTo(instance));
  }

  /** BUILDER:OP-REFERENCE-LIST-CONTAINS-REFERENCE */
  containsReference(reference: Reference<TClass>): boolean {
    return this.#references.includes(reference);
  }

  /** BUILDER:OP-REFERENCE-LIST-CONTAINS */
  contains(instance: TClass): boolean {
    return this.#resolved().includes(instance);
  }

  /** BUILDER:OP-REFERENCE-LIST-ELEMENT-AT */
  elementAt(index: number): TClass {
    return this.item(index);
  }

  /** BUILDER:OP-REFERENCE-LIST-ANY-MATCHING */
  anyMatching(value: (value: TClass) => boolean): boolean {
    return this.#resolved().some(value);
  }

  /** BUILDER:OP-REFERENCE-LIST-ANY */
  any(): boolean {
    return this.#resolved().length > 0;
  }

  /**
   * BUILDER:OP-REFERENCE-LIST-ALL
   *
   * False as soon as a reference is not resolved, and true for an empty list.
   */
  all(value: (value: TClass) => boolean): boolean {
    return this.#references.every(
      (reference) => reference.isResolved && value(reference.resolved()),
    );
  }

  /** BUILDER:OP-REFERENCE-LIST-WHERE */
  where(predicate: (value: TClass) => boolean): Iterable<TClass> {
    return this.#resolved().filter(predicate);
  }

  /** BUILDER:OP-REFERENCE-LIST-SELECT */
  select<TOtherClass>(
    mapper: (value: TClass) => TOtherClass,
  ): Iterable<TOtherClass> {
    return this.#resolved().map(mapper);
  }

  /**
   * BUILDER:OP-REFERENCE-LIST-INDEX-OF
   *
   * The index of the reference to an object, among every reference.
   * @throws {Error} When no reference has the object.
   */
  indexOf(item: TClass): number {
    const index = this.#references.findIndex(
      (reference) => reference.isResolved && reference.resolved() === item,
    );
    if (index < 0) throw new Error("Item not found");
    return index;
  }

  /** BUILDER:OP-REFERENCE-LIST-INSERT */
  insert(index: number, item: TClass): void {
    if (index < 0 || index > this.#references.length)
      throw new RangeError(`No index ${index}.`);
    this.#references.splice(index, 0, Reference.resolvedTo(item));
  }

  /** BUILDER:OP-REFERENCE-LIST-REMOVE-AT */
  removeAt(index: number): void {
    this.#at(index);
    this.#references.splice(index, 1);
  }

  /** BUILDER:OP-REFERENCE-LIST-CLEAR */
  clear(): void {
    this.#references.length = 0;
  }

  /** BUILDER:OP-REFERENCE-LIST-COPY-TO */
  copyTo(array: TClass[], arrayIndex: number): void {
    this.#resolved().forEach((item, offset) => {
      array[arrayIndex + offset] = item;
    });
  }

  /** BUILDER:OP-REFERENCE-LIST-REMOVE */
  remove(item: TClass): boolean {
    const index = this.#references.findIndex(
      (reference) => reference.isResolved && reference.resolved() === item,
    );
    if (index < 0) return false;
    this.#references.splice(index, 1);
    return true;
  }

  /** BUILDER:OP-REFERENCE-LIST-GET-ENUMERATOR */
  getEnumerator(): Iterator<TClass> {
    return this[Symbol.iterator]();
  }

  [Symbol.iterator](): Iterator<TClass> {
    return this.#resolved()[Symbol.iterator]();
  }

  #resolved(): TClass[] {
    return this.#references
      .filter((reference) => reference.isResolved)
      .map((reference) => reference.resolved());
  }

  #at(index: number): Reference<TClass> {
    const reference = this.#references[index];
    if (reference === undefined) throw new RangeError(`No index ${index}.`);
    return reference;
  }
}
