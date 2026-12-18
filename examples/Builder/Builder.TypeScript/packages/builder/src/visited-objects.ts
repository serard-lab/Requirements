import type { IBuilder } from "./i-builder.ts";

/**
 * The objects that a build of a graph has met, by identity: a builder that
 * meets itself again returns its reference instead of building twice.
 */
export class VisitedObjects {
  readonly #visited = new Map<unknown, IBuilder>();

  /**
   * BUILDER:OP-IS-VISITED
   *
   * Whether the object was met before. The first call with an object records
   * it, with the builder that met it, and returns false. Null and undefined are
   * never visited.
   */
  isVisited(obj: unknown, builder: IBuilder): boolean {
    if (obj === null || obj === undefined) return false;
    if (this.#visited.has(obj)) return true;
    this.#visited.set(obj, builder);
    return false;
  }
}
