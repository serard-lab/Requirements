import { test } from "vitest";
import { ValidatedResult, ValidationError } from "@rac-local/result";
import { type ValidationResult } from "@rac-local/builder";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_VALID_002 } from "@rac-local/builder-requirements";

test(AC_VALID_002.id, async () => {
  const builder = new ProbeBuilder();
  builder.onValidate = async () =>
    ValidatedResult.failure<ValidationResult>(
      new ValidationError("validate step failed", ["Source"]),
    );
  const built = await builder.buildAsync();
  expectThat(
    AC_VALID_002,
    built.isFailure &&
      built.validationResult?.errorMessage === "validate step failed",
  );
  expectThat(
    AC_VALID_002,
    built.validationResult?.memberNames.join() === "Source" &&
      builder.instantiations === 0,
  );
});
