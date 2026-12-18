export interface ITypedStore<_T, _TError extends Error> {
  typedKey(): [string, number];
}
