import { AbstractStore } from "./abstract-store.ts";
import type { ITypedStore } from "./i-typed-store.ts";

export abstract class AbstractTypedStore<T, TError extends Error>
  extends AbstractStore<T>
  implements ITypedStore<T, TError>
{
  // The state goes here.

  override async loadAsync(token?: AbortSignal): Promise<T> {
    void token;
    throw new Error("Not yet implemented");
  }

  protected override check(value: T): Error {
    void value;
    throw new Error("Not yet implemented");
  }

  typedKey(): [string, number] {
    throw new Error("Not yet implemented");
  }
}
