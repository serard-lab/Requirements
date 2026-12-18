import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_TAP_001 } from "@rac-local/result-requirements";
import { error, expectThat, same, sample, withEverySample } from "./samples.ts";

test(AC_TAP_001.id, async () => {
  await withEverySample(1, (t) => {
    const value = sample(t);
    const seen: unknown[] = [];
    const add = (x: unknown) => {
      seen.push(x);
    };
    const success = ValidatedResult.success<unknown>(value);
    expectThat(AC_TAP_001, same(success.tap(add), success));
    const failure = ValidatedResult.failure<unknown>(error());
    expectThat(AC_TAP_001, same(failure.tap(add), failure));
    const typedSuccess = TypedResult.success<unknown, string>(value);
    expectThat(AC_TAP_001, typedSuccess.tap(add).equals(typedSuccess));
    const typedFailure = TypedResult.failure<unknown, string>("e");
    expectThat(AC_TAP_001, typedFailure.tap(add).equals(typedFailure));
    expectThat(AC_TAP_001, seen.length === 2 && seen.every((x) => x === value));
  });
});
