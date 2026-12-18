import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_STATE_002 } from "@rac-local/result-requirements";
import { expectThat, sample, withEverySample } from "./samples.ts";

test(AC_STATE_002.id, async () => {
  await withEverySample(2, (t) => {
    const value = sample(t);
    const validated = ValidatedResult.success(value);
    expectThat(AC_STATE_002, validated.isSuccess && validated.value === value);
    expectThat(
      AC_STATE_002,
      validated.validationResults.length === 0 &&
        validated.validationResult === undefined,
    );
    const typed = TypedResult.success(value);
    expectThat(AC_STATE_002, typed.isSuccess && typed.value === value);
  });
});
