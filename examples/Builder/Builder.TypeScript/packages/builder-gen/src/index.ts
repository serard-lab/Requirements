/**
 * Writes the builders of the classes that a @builder JSDoc tag marks: the
 * TypeScript form of C#'s Builder source generator. Each source file gets a
 * module next to it, named after it, such as targets.builder.g.ts for
 * targets.ts.
 * @packageDocumentation
 */

import { readFileSync, writeFileSync } from "node:fs";
import { basename, dirname, join } from "node:path";

import { format } from "prettier";

import { read, type Target } from "./read.ts";
import { write } from "./write.ts";

export type { Instantiation, Property, Shape, Target } from "./read.ts";

/** What generate did with a source file. */
export interface Generated {
  readonly source: string;
  readonly output: string;
  readonly targets: readonly string[];
  /** Whether the output was written, which it is only when it changed. */
  readonly written: boolean;
}

/** The module that holds the builders of a source file. */
export const outputOf = (source: string): string =>
  join(
    dirname(source),
    `${basename(source).replace(/\.ts$/, "")}.builder.g.ts`,
  );

/**
 * Writes the builders of the classes of some source files. A class whose
 * collection holds a class of another of these files gets the builder of its
 * items, as with one file. An output that is already up to date is left as it
 * is, so a read-only checkout passes as long as nothing changed.
 * Prettier formats each output with its default options, so that the module
 * reads as one that someone wrote.
 * @throws {Error} When a class cannot have a builder, or an output that
 * changed cannot be written.
 */
export const generate = async (
  sources: readonly string[],
): Promise<Generated[]> => {
  const models = sources.map((source) => ({
    source,
    model: read(source, readFileSync(source, "utf8")),
  }));
  const known = new Map<string, Target>(
    models.flatMap(({ model }) =>
      model.targets.map((target) => [target.name, target] as const),
    ),
  );
  const generated: Generated[] = [];
  for (const { source, model } of models) {
    const output = outputOf(source);
    const text = await format(write(model, basename(source), known), {
      filepath: output,
    });
    const targets = model.targets.map((target) => target.name);
    if (existing(output) === text) {
      generated.push({ source, output, targets, written: false });
      continue;
    }
    try {
      writeFileSync(output, text, "utf8");
    } catch (error) {
      throw new Error(
        `${output} is out of date and cannot be written (${String(error)}). In a rac workspace, run ` +
          "rac run --write packages -- npm install.",
        { cause: error },
      );
    }
    generated.push({ source, output, targets, written: true });
  }
  return generated;
};

const existing = (path: string): string | undefined => {
  try {
    return readFileSync(path, "utf8");
  } catch {
    return undefined;
  }
};
