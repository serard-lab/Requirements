export class Options {
  // The state goes here.

  get count(): number {
    throw new Error("Not yet implemented");
  }

  withCount(count: number): Options {
    void count;
    throw new Error("Not yet implemented");
  }

  get note(): string | undefined {
    throw new Error("Not yet implemented");
  }

  withNote(note: string | undefined): Options {
    void note;
    throw new Error("Not yet implemented");
  }
}
