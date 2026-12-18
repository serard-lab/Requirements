import { test } from "vitest";
import { StrictAccountBuilder, expectThat } from "./samples.ts";
import { InvalidOperation } from "./targets.ts";
import { AC_GEN_009 } from "@rac-local/builder-requirements";

test(AC_GEN_009.id, async () => {
  const failed = await new StrictAccountBuilder().buildResultAsync(
    new AbortController().signal,
  );
  expectThat(
    AC_GEN_009,
    failed.isFailure &&
      failed.error instanceof InvalidOperation &&
      failed.error.message === "Owner is required.",
  );
  const built = await new StrictAccountBuilder()
    .withOwner("Ada")
    .buildResultAsync(new AbortController().signal);
  expectThat(
    AC_GEN_009,
    built.isSuccess && built.valueOrThrow().owner === "Ada",
  );
});
