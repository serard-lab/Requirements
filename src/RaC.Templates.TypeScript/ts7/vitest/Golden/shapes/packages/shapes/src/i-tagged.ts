import { Color } from "./color.ts";

export interface ITagged {
  readonly title: string;
  readonly tags: readonly string[] | undefined;
  readonly color: Color;
}
