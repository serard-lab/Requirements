export interface INamed<T> {
  readonly name: string;
  nick: string | undefined;
  rename(name: string): void;
  visit(each: (value: T) => boolean): readonly T[];
}
