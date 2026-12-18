import { test } from "vitest";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_BUILD_001 } from "@rac-local/builder-requirements";

test(AC_BUILD_001.id, async () => {
  const builder = new ProbeBuilder();
  const built = await builder.buildAsync();
  expectThat(
    AC_BUILD_001,
    built.isSuccess &&
      built.valueOrThrow().isResolved &&
      built.valueOrThrow().resolved() === "made",
  );
  expectThat(AC_BUILD_001, builder.calls.join() === "validate,instantiate");
});
