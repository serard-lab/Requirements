import { test } from "vitest";
import { MemberName, ValidationResult } from "@rac-local/builder";
import { Item, expectThat, thrown } from "./samples.ts";
import { AC_ERRORS_003 } from "@rac-local/builder-requirements";

test(AC_ERRORS_003.id, async () => {
  // C#'s ArgumentNullException is a TypeError.
  const validation = new ValidationResult();
  const name = new MemberName("name", Item);
  expectThat(
    AC_ERRORS_003,
    thrown(() => validation.addError(name, null as unknown as Error)) instanceof
      TypeError,
  );
  expectThat(
    AC_ERRORS_003,
    thrown(() =>
      validation.addErrors(name, null as unknown as Error[]),
    ) instanceof TypeError,
  );
  expectThat(
    AC_ERRORS_003,
    thrown(() =>
      validation.addErrorPairs(null as unknown as [MemberName, Error][]),
    ) instanceof TypeError,
  );
  expectThat(AC_ERRORS_003, validation.isSuccess);
});
