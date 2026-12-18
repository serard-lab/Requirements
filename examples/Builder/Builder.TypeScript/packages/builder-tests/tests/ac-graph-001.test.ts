import { test } from "vitest";
import { ValidatedResult } from "@rac-local/result";
import { type Reference } from "@rac-local/builder";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_GRAPH_001 } from "@rac-local/builder-requirements";

test(AC_GRAPH_001.id, async () => {
  let nested: ValidatedResult<Reference<string>> | undefined;
  const builder = new ProbeBuilder();
  builder.onInstantiate = async (reference, visited, token) => {
    nested = await builder.buildAsync(visited, token);
    return ValidatedResult.success(reference.resolve("recursive"));
  };
  const built = await builder.buildAsync();
  // The nested build met the builder in the visited objects: it returned the reference before its resolution.
  expectThat(
    AC_GRAPH_001,
    nested !== undefined &&
      nested.isSuccess &&
      nested.valueOrThrow() === builder.reference(),
  );
  expectThat(
    AC_GRAPH_001,
    built.valueOrThrow().resolved() === "recursive" &&
      builder.instantiations === 1,
  );
});
