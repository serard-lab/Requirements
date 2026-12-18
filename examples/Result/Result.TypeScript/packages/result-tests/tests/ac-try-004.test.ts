import { test } from "vitest";
import { Result, TypedResult } from "@rac-local/result";
import { AC_TRY_004 } from "@rac-local/result-requirements";
import {
  ArgumentError,
  InvalidOperationError,
  expectThat,
  rejected,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_TRY_004.id, async () => {
  await withEverySample(1, async (t) => {
    const value = sample(t);
    const success = await Result.fromTryAsync(
      InvalidOperationError,
      async () => value,
    );
    expectThat(AC_TRY_004, success.equals(TypedResult.success(value)));
    const thrown = new InvalidOperationError("boom");
    const failure = await Result.fromTryAsync(InvalidOperationError, () =>
      Promise.reject(thrown),
    );
    expectThat(AC_TRY_004, failure.error === thrown);
    const other = new ArgumentError("unexpected");
    const caught = await rejected(() =>
      Result.fromTryAsync(InvalidOperationError, async () => {
        await Promise.resolve();
        throw other;
      }),
    );
    expectThat(AC_TRY_004, caught === other);
  });
});
