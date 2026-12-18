import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_VALUE_002 } from "@rac-local/result-requirements";
import { error, expectThat, sample, withEverySample } from "./samples.ts";

test(AC_VALUE_002.id, async () => {
  await withEverySample(1, (t) => {
    const value = sample(t);
    const fallback = sample(t, 7);
    expectThat(
      AC_VALUE_002,
      ValidatedResult.success(value).valueOrDefault(fallback) === value,
    );
    expectThat(
      AC_VALUE_002,
      ValidatedResult.failure<unknown>(error()).valueOrDefault(fallback) ===
        fallback,
    );
    expectThat(
      AC_VALUE_002,
      TypedResult.success<unknown, string>(value).valueOrDefault(fallback) ===
        value,
    );
    expectThat(
      AC_VALUE_002,
      TypedResult.failure<unknown, string>("e").valueOrDefault(fallback) ===
        fallback,
    );
  });
});
