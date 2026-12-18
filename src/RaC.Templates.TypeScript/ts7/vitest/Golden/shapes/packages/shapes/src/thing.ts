import { Color } from "./color.ts";
import type { IEvent } from "./i-event.ts";
import type { IMessage } from "./i-message.ts";
import type { INamed } from "./i-named.ts";
import type { ITagged } from "./i-tagged.ts";
import { Options } from "./options.ts";

export class Thing<T> implements INamed<T> {
  // The state goes here.

  constructor(item: T) {
    void item;
    throw new Error("Not yet implemented");
  }

  static withItemAndSizeAndRatio<T>(
    item: T,
    size: bigint,
    ratio: number | undefined,
  ): Thing<T> {
    void item;
    void size;
    void ratio;
    throw new Error("Not yet implemented");
  }

  get item(): T {
    throw new Error("Not yet implemented");
  }

  get last(): T | undefined {
    throw new Error("Not yet implemented");
  }

  get size(): bigint {
    throw new Error("Not yet implemented");
  }

  set size(size: bigint) {
    void size;
    throw new Error("Not yet implemented");
  }

  get name(): string {
    throw new Error("Not yet implemented");
  }

  get nick(): string | undefined {
    throw new Error("Not yet implemented");
  }

  set nick(nick: string | undefined) {
    void nick;
    throw new Error("Not yet implemented");
  }

  rename(name: string): void {
    void name;
    throw new Error("Not yet implemented");
  }

  visit(each: (value: T) => boolean): readonly T[] {
    void each;
    throw new Error("Not yet implemented");
  }

  find(name: string): T | undefined {
    void name;
    throw new Error("Not yet implemented");
  }

  findWithKeyAndDone(
    key: (value: T) => string | undefined,
    done: () => void,
  ): readonly (string | undefined)[] | undefined {
    void key;
    void done;
    throw new Error("Not yet implemented");
  }

  /** SHAPES:OP-SEND */
  send(message: IMessage): IEvent | undefined {
    void message;
    throw new Error("Not yet implemented: SHAPES:OP-SEND");
  }

  link(other: ITagged, type: Color): ITagged {
    void other;
    void type;
    throw new Error("Not yet implemented");
  }

  static make<U>(first: U, all: readonly (U | undefined)[]): Options {
    void first;
    void all;
    throw new Error("Not yet implemented");
  }
}
