import { Color } from "./color.ts";
import type { ITagged } from "./i-tagged.ts";

export class Label implements ITagged {
  readonly title: string;
  readonly tags: readonly string[] | undefined;
  readonly color: Color;

  constructor(
    title: string,
    tags: readonly string[] | undefined,
    color: Color,
  ) {
    this.title = title;
    this.tags = tags;
    this.color = color;
  }
}
