import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_MAP_003 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  length,
  same,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_MAP_003.id, async () => {
  await withEverySample(2, async (t, u) => {
    const mapper = (value: unknown) => sample(u, length(value));
    for (const input of [
      ValidatedResult.success<unknown>(sample(t)),
      ValidatedResult.failure<unknown>(error()),
    ]) {
      expectThat(
        AC_MAP_003,
        same(
          await input.mapAsync(async (value) => mapper(value)),
          input.map(mapper),
        ),
      );
    }
    for (const input of [
      TypedResult.success<unknown, string>(sample(t)),
      TypedResult.failure<unknown, string>("e"),
    ]) {
      expectThat(
        AC_MAP_003,
        (await input.mapAsync(async (value) => mapper(value))).equals(
          input.map(mapper),
        ),
      );
    }
  });
});
