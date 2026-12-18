import { Parcel } from "./parcel.ts";

export class PendingParcel<T> implements PromiseLike<Parcel<T>> {
  // The state goes here.

  constructor(value: Promise<Parcel<T>>) {
    void value;
    throw new Error("Not yet implemented");
  }

  /** LIBRARY:OP-OPEN */
  async openAsync(): Promise<T> {
    throw new Error("Not yet implemented: LIBRARY:OP-OPEN");
  }

  then<F, R>(
    onfulfilled?: (value: Parcel<T>) => F | PromiseLike<F>,
    onrejected?: (reason: unknown) => R | PromiseLike<R>,
  ): PromiseLike<F | R> {
    void onfulfilled;
    void onrejected;
    throw new Error("Not yet implemented");
  }
}
