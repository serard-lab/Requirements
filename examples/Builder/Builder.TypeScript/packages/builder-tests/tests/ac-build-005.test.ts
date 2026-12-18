import { test } from "vitest";
import { ValidatedResult } from "@rac-local/result";
import { Reference } from "@rac-local/builder";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_BUILD_005 } from "@rac-local/builder-requirements";

test(AC_BUILD_005.id, async () => {
  const builder = new ProbeBuilder();
  builder.onInstantiate = async () =>
    ValidatedResult.success(Reference.unresolved<string>());
  const built = await builder.buildAsync();
  expectThat(
    AC_BUILD_005,
    built.isFailure &&
      built.validationResult?.errorMessage ===
        "Instantiate must return the provided reference or a resolved reference.",
  );
  expectThat(AC_BUILD_005, !builder.reference().isResolved);
});
