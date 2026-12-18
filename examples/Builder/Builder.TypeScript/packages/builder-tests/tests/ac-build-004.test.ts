import { test } from "vitest";
import { ValidatedResult } from "@rac-local/result";
import { Reference } from "@rac-local/builder";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_BUILD_004 } from "@rac-local/builder-requirements";

test(AC_BUILD_004.id, async () => {
  const builder = new ProbeBuilder();
  builder.onInstantiate = async () =>
    ValidatedResult.success(Reference.resolvedTo("from another reference"));
  const built = await builder.buildAsync();
  expectThat(
    AC_BUILD_004,
    built.isSuccess && built.valueOrThrow() === builder.reference(),
  );
  expectThat(
    AC_BUILD_004,
    builder.reference().resolved() === "from another reference",
  );
});
