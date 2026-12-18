import type { IStore } from "./i-store.ts";

/** LIBRARY:OP-FILL */
export function fill<T, TStore extends IStore<T>>(
  store: TStore,
  values: Iterable<T>,
): TStore {
  void store;
  void values;
  throw new Error("Not yet implemented: LIBRARY:OP-FILL");
}
