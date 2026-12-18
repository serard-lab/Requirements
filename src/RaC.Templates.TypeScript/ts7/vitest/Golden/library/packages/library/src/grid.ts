import { ValidationError } from "./validation-error.ts";

export class Grid {
  // The state goes here.

  item(row: number, column: number): string {
    void row;
    void column;
    throw new Error("Not yet implemented");
  }

  setItem(row: number, column: number, value: string): void {
    void row;
    void column;
    void value;
    throw new Error("Not yet implemented");
  }

  tryFind(name: string): number | undefined {
    void name;
    throw new Error("Not yet implemented");
  }

  positions(): Iterator<number> {
    throw new Error("Not yet implemented");
  }

  pairs(): Iterable<[string, number | undefined]> {
    throw new Error("Not yet implemented");
  }

  validate(kind: abstract new (...args: never[]) => unknown): ValidationError {
    void kind;
    throw new Error("Not yet implemented");
  }
}
