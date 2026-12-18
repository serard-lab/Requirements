import { test } from "vitest";
import {
  TypedResult,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import { AC_VALUE_003 } from "@rac-local/result-requirements";
import { error, expectThat, sample, withEverySample } from "./samples.ts";

test(AC_VALUE_003.id, async () => {
  await withEverySample(1, (t) => {
    const value = sample(t);
    const seen: unknown[] = [];
    const fallback = (errors: readonly ValidationError[]) => {
      seen.push(errors.length);
      return sample(t, errors.length + 10);
    };
    const typedFallback = (failure: string) => {
      seen.push(failure);
      return sample(t, failure.length + 10);
    };
    expectThat(
      AC_VALUE_003,
      ValidatedResult.success(value).valueOrElse(fallback) === value,
    );
    expectThat(
      AC_VALUE_003,
      ValidatedResult.failure(error()).valueOrElse(fallback) === sample(t, 11),
    );
    expectThat(
      AC_VALUE_003,
      TypedResult.success<unknown, string>(value).valueOrElse(typedFallback) ===
        value,
    );
    expectThat(
      AC_VALUE_003,
      TypedResult.failure<unknown, string>("ee").valueOrElse(typedFallback) ===
        sample(t, 12),
    );
    expectThat(AC_VALUE_003, seen.join() === "1,ee");
  });
});
