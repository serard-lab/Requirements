import { test } from "vitest";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_BUILD_002 } from "@rac-local/builder-requirements";

test(AC_BUILD_002.id, async () => {
  // JavaScript runs a program on one thread: the 20 builds are tasks, which interleave while the first one waits.
  const builder = new ProbeBuilder();
  const builds = await Promise.all(
    Array.from({ length: 20 }, () =>
      builder.buildAsync(undefined, new AbortController().signal),
    ),
  );
  expectThat(
    AC_BUILD_002,
    builds.every((built) => built.isSuccess),
  );
  expectThat(
    AC_BUILD_002,
    builds.every((built) => built.valueOrThrow() === builds[0]?.valueOrThrow()),
  );
  expectThat(
    AC_BUILD_002,
    builder.instantiations === 1 &&
      builds[0]?.valueOrThrow().resolved() === "made",
  );
});
