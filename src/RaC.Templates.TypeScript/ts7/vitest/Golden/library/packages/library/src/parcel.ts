import { PendingParcel } from "./pending-parcel.ts";

export class Parcel<T> {
  readonly content: T;

  constructor(content: T) {
    this.content = content;
  }

  open(): T {
    throw new Error("Not yet implemented");
  }

  wrap<U>(map: (value: T) => U): PendingParcel<U> {
    void map;
    throw new Error("Not yet implemented");
  }
}
