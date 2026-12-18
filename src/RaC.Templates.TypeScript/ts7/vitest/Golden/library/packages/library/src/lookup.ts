import { AbstractStore } from "./abstract-store.ts";

export class Lookup<TKey, TValue, TMaker extends AbstractStore<TValue>> {
  // The state goes here.

  constructor(makerClass: new () => TMaker) {
    void makerClass;
    throw new Error("Not yet implemented");
  }

  make(key: TKey): TMaker {
    void key;
    throw new Error("Not yet implemented");
  }
}
