import { test } from "vitest";
import { Result, TypedResult } from "@rac-local/result";
import { AC_STATE_005 } from "@rac-local/result-requirements";
import { expectThat, sample, withEverySample } from "./samples.ts";

test(AC_STATE_005.id, async () => {
  // There is one plain success and one plain failure, so === and a Set compare them as values.
  expectThat(
    AC_STATE_005,
    Result.success() === Result.success() &&
      Result.failure() === Result.failure(),
  );
  expectThat(AC_STATE_005, Result.success() !== Result.failure());
  expectThat(
    AC_STATE_005,
    Result.success().equals(Result.success()) &&
      !Result.success().equals(Result.failure()),
  );
  expectThat(
    AC_STATE_005,
    new Set([Result.success(), Result.failure(), Result.success()]).size === 2,
  );

  await withEverySample(1, (t) => {
    const success = (number: number) =>
      TypedResult.success<unknown, string>(sample(t, number));
    expectThat(AC_STATE_005, success(1).equals(success(1)));
    expectThat(AC_STATE_005, !success(1).equals(success(2)));
    expectThat(
      AC_STATE_005,
      TypedResult.failure("e").equals(TypedResult.failure("e")),
    );
    expectThat(
      AC_STATE_005,
      !TypedResult.failure("e1").equals(TypedResult.failure("e2")),
    );
    expectThat(AC_STATE_005, !success(1).equals(TypedResult.failure("e")));
    expectThat(AC_STATE_005, success(1).hashCode() === success(1).hashCode());
  });
});
