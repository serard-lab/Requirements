import { test } from "vitest";
import { ValidatedResult, ValidationError } from "@rac-local/result";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_BUILD_006 } from "@rac-local/builder-requirements";

test(AC_BUILD_006.id, async () => {
  const builder = new ProbeBuilder();
  builder.onInstantiate = async () =>
    ValidatedResult.failure(
      new ValidationError("instantiate failed", ["Name"]),
    );
  const built = await builder.buildAsync();
  expectThat(
    AC_BUILD_006,
    built.isFailure &&
      built.validationResult?.errorMessage === "instantiate failed" &&
      built.validationResult.memberNames.join() === "Name",
  );
  expectThat(AC_BUILD_006, !builder.reference().isResolved);
});
