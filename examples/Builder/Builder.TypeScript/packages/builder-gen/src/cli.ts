#!/usr/bin/env node
/**
 * builder-gen <file.ts>...: writes the builders of the classes that a
 * @builder tag marks in each file, next to it. A package runs it from its
 * postinstall script, as C#'s source generator runs with each build.
 */

import { generate } from "./index.ts";

const sources = process.argv.slice(2);
if (sources.length === 0) {
  console.error("Usage: builder-gen <file.ts>...");
  process.exitCode = 2;
} else {
  try {
    for (const generated of await generate(sources)) {
      const state = generated.written ? "wrote" : "up to date:";
      console.log(
        `builder-gen: ${state} ${generated.output} (${generated.targets.join(", ")})`,
      );
    }
  } catch (error) {
    console.error(
      `builder-gen: ${error instanceof Error ? error.message : String(error)}`,
    );
    process.exitCode = 1;
  }
}
