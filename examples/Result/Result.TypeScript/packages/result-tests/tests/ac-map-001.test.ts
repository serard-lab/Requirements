import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_MAP_001 } from "@rac-local/result-requirements";
import { expectThat, sample, withEverySample } from "./samples.ts";

test(AC_MAP_001.id, async () => {
  await withEverySample(2, (t, u) => {
    const expected = sample(u, 84);
    const validated = ValidatedResult.success(sample(t)).map(() => expected);
    expectThat(AC_MAP_001, validated.isSuccess && validated.value === expected);
    const typed = TypedResult.success<unknown, string>(sample(t)).map(
      () => expected,
    );
    expectThat(AC_MAP_001, typed.equals(TypedResult.success(expected)));
  });
});
