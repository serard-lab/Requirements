export class Entries<T extends object> extends Array<T> {
  // The state goes here.

  snapshot(): T[] {
    throw new Error("Not yet implemented");
  }

  recent(count: number): T[] {
    void count;
    throw new Error("Not yet implemented");
  }
}
