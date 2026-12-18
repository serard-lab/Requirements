export class StoredAttribute {
  // The state goes here.

  get name(): string | undefined {
    throw new Error("Not yet implemented");
  }

  set name(name: string | undefined) {
    void name;
    throw new Error("Not yet implemented");
  }

  get kind(): (abstract new (...args: never[]) => unknown) | undefined {
    throw new Error("Not yet implemented");
  }

  set kind(kind: (abstract new (...args: never[]) => unknown) | undefined) {
    void kind;
    throw new Error("Not yet implemented");
  }
}
