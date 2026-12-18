import { Reference } from "./reference.ts";

export interface IReferenceList<
  TClass extends object,
> extends Iterable<TClass> {
  readonly queryable: Iterable<TClass>;
  asEnumerable(): Iterable<TClass>;
  elementAt(index: number): TClass;
  anyMatching(value: (value: TClass) => boolean): boolean;
  any(): boolean;
  addReference(reference: Reference<TClass>): void;
  containsReference(reference: Reference<TClass>): boolean;
}
