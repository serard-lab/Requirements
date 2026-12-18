import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_BIND_003 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  length,
  same,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_BIND_003.id, async () => {
  await withEverySample(1, async (t) => {
    const binder = (value: unknown) =>
      length(value) > 2
        ? ValidatedResult.success(length(value))
        : ValidatedResult.failure<number>(error(3));
    const typedBinder = (value: unknown) =>
      length(value) > 2
        ? TypedResult.success<number, string>(length(value))
        : TypedResult.failure<number, string>("short");
    for (const input of [
      ValidatedResult.success<unknown>(sample(t, 1)),
      ValidatedResult.success<unknown>(sample(t, 1000)),
      ValidatedResult.failure<unknown>(error()),
    ]) {
      expectThat(AC_BIND_003, same(input.then_(binder), input.bind(binder)));
      expectThat(
        AC_BIND_003,
        same(
          await input.thenAsync(async (value) => binder(value)),
          input.bind(binder),
        ),
      );
    }
    for (const input of [
      TypedResult.success<unknown, string>(sample(t, 1)),
      TypedResult.success<unknown, string>(sample(t, 1000)),
      TypedResult.failure<unknown, string>("e"),
    ]) {
      expectThat(
        AC_BIND_003,
        input.then_(typedBinder).equals(input.bind(typedBinder)),
      );
      expectThat(
        AC_BIND_003,
        (await input.thenAsync(async (value) => typedBinder(value))).equals(
          input.bind(typedBinder),
        ),
      );
    }
  });
});
