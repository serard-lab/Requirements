export interface IStore<T> {
  loadAsync(token?: AbortSignal): Promise<T>;
  key(): string;
}
