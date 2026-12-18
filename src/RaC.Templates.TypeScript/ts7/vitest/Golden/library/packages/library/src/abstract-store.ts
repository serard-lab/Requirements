import type { IStore } from "./i-store.ts";

export abstract class AbstractStore<T> implements IStore<T> {
  // The state goes here.

  /** LIBRARY:OP-LOAD */
  async loadAsync(token?: AbortSignal): Promise<T> {
    void token;
    throw new Error("Not yet implemented: LIBRARY:OP-LOAD");
  }

  key(): string {
    throw new Error("Not yet implemented");
  }

  protected async saveAsync(value: T, token?: AbortSignal): Promise<void> {
    void value;
    void token;
    throw new Error("Not yet implemented");
  }

  protected abstract check(value: T): Error;

  protected static describe(value: unknown | undefined): string {
    void value;
    throw new Error("Not yet implemented");
  }
}
