import { test } from "vitest";
import { ValidationResult } from "@rac-local/builder";
import { expectThat } from "./samples.ts";
import { AC_ERRORS_001 } from "@rac-local/builder-requirements";

test(AC_ERRORS_001.id, async () => {
  const validation = new ValidationResult();
  expectThat(AC_ERRORS_001, validation.isSuccess);
  const error = validation.toValidationError();
  expectThat(
    AC_ERRORS_001,
    error.errorMessage === "Validation failed." &&
      error.memberNames.length === 0,
  );
});
