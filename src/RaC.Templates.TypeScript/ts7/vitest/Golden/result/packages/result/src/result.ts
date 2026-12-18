export class Result<T, E> {
  // The state goes here.

  private constructor() {}

  get isOk(): boolean {
    throw new Error("Not yet implemented");
  }

  get value(): T {
    throw new Error("Not yet implemented");
  }

  get error(): E {
    throw new Error("Not yet implemented");
  }

  static ok<T, E>(value: T): Result<T, E> {
    void value;
    throw new Error("Not yet implemented");
  }

  static err<T, E>(error: E): Result<T, E> {
    void error;
    throw new Error("Not yet implemented");
  }

  /** RESULT:OP-MAP */
  map<U>(transform: (value: T) => U): Result<U, E> {
    void transform;
    throw new Error("Not yet implemented: RESULT:OP-MAP");
  }
}
