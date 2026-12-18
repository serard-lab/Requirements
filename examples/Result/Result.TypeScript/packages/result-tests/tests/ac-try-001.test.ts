import { test } from "vitest";
import { Result, TypedResult } from "@rac-local/result";
import { AC_TRY_001 } from "@rac-local/result-requirements";
import {
  InvalidOperationError,
  expectThat,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_TRY_001.id, async () => {
  await withEverySample(1, (t) => {
    const value = sample(t);
    const result = Result.fromTry(InvalidOperationError, () => value);
    expectThat(AC_TRY_001, result.equals(TypedResult.success(value)));
  });
});
