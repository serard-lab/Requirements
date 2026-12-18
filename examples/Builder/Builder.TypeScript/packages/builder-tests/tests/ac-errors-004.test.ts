import { test } from "vitest";
import { MemberName, ValidationResult } from "@rac-local/builder";
import { Item, expectThat } from "./samples.ts";
import { AC_ERRORS_004 } from "@rac-local/builder-requirements";

test(AC_ERRORS_004.id, async () => {
  const validation = new ValidationResult();
  validation.addErrors(new MemberName("name", Item), []);
  expectThat(AC_ERRORS_004, !validation.isSuccess);
  const error = validation.toValidationError();
  expectThat(
    AC_ERRORS_004,
    error.errorMessage === "Validation failed." &&
      error.memberNames.join() === `${Item.name}.name`,
  );
});
