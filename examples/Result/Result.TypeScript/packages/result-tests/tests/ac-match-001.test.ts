import { test } from "vitest";
import { Result, TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_MATCH_001 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  sameErrors,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_MATCH_001.id, async () => {
  expectThat(
    AC_MATCH_001,
    Result.success().match(
      () => "success",
      () => "failure",
    ) === "success",
  );
  expectThat(
    AC_MATCH_001,
    Result.failure().match(
      () => "success",
      () => "failure",
    ) === "failure",
  );

  await withEverySample(2, (t, e) => {
    const value = sample(t);
    expectThat(
      AC_MATCH_001,
      ValidatedResult.success(value).match<unknown>(
        (v) => v,
        () => "failure",
      ) === value,
    );
    const failure = error();
    const received = ValidatedResult.failure(failure).match<unknown>(
      () => "success",
      (errors) => errors,
    );
    expectThat(
      AC_MATCH_001,
      Array.isArray(received) && sameErrors(received, [failure]),
    );

    expectThat(
      AC_MATCH_001,
      TypedResult.success(value).match<unknown>(
        (v) => v,
        () => "failure",
      ) === value,
    );
    const typedError = sample(e);
    expectThat(
      AC_MATCH_001,
      TypedResult.failure(typedError).match<unknown>(
        () => "success",
        (x) => x,
      ) === typedError,
    );
  });
});
