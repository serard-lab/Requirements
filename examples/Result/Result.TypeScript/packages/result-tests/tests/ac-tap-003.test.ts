import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_TAP_003 } from "@rac-local/result-requirements";
import { error, expectThat, same, sample, withEverySample } from "./samples.ts";

test(AC_TAP_003.id, async () => {
  await withEverySample(1, async (t) => {
    for (const input of [
      ValidatedResult.success<unknown>(sample(t)),
      ValidatedResult.failure<unknown>(error()),
    ]) {
      const sync: unknown[] = [];
      const async: unknown[] = [];
      const expected = input
        .tap((v) => sync.push(v))
        .tapError((e) => sync.push(e.length));
      const actual = await (
        await input.tapAsync(async (v) => {
          async.push(v);
        })
      ).tapErrorAsync(async (e) => {
        async.push(e.length);
      });
      expectThat(
        AC_TAP_003,
        same(actual, expected) && sync.join() === async.join(),
      );
    }
    for (const input of [
      TypedResult.success<unknown, string>(sample(t)),
      TypedResult.failure<unknown, string>("e"),
    ]) {
      const sync: unknown[] = [];
      const async: unknown[] = [];
      const expected = input
        .tap((v) => sync.push(v))
        .tapError((e) => sync.push(e));
      const actual = await (
        await input.tapAsync(async (v) => {
          async.push(v);
        })
      ).tapErrorAsync(async (e) => {
        async.push(e);
      });
      expectThat(
        AC_TAP_003,
        actual.equals(expected) && sync.join() === async.join(),
      );
    }
  });
});
