import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_BIND_005 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  length,
  same,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_BIND_005.id, async () => {
  await withEverySample(1, (t) => {
    const f = (x: unknown) =>
      length(x) % 2 === 0
        ? ValidatedResult.success(`f${String(x)}`)
        : ValidatedResult.failure<string>(error(5));
    const g = (y: string) =>
      y.length > 3
        ? ValidatedResult.success(y.length)
        : ValidatedResult.failure<number>(error(6));
    for (const number of [1, 10, 100, 1000]) {
      const value = sample(t, number);
      expectThat(
        AC_BIND_005,
        same(ValidatedResult.success(value).bind(f), f(value)),
      );
    }
    for (const r of [
      ValidatedResult.success<unknown>(sample(t, 1)),
      ValidatedResult.success<unknown>(sample(t, 10)),
      ValidatedResult.failure<unknown>(error()),
    ]) {
      expectThat(
        AC_BIND_005,
        same(
          r.bind((x) => ValidatedResult.success(x)),
          r,
        ),
      );
      expectThat(
        AC_BIND_005,
        same(
          r.bind(f).bind(g),
          r.bind((x) => f(x).bind(g)),
        ),
      );
    }

    const tf = (x: unknown) =>
      length(x) % 2 === 0
        ? TypedResult.success<string, string>(`f${String(x)}`)
        : TypedResult.failure<string, string>("odd");
    const tg = (y: string) =>
      y.length > 3
        ? TypedResult.success<number, string>(y.length)
        : TypedResult.failure<number, string>("short");
    for (const number of [1, 10, 100, 1000]) {
      const value = sample(t, number);
      expectThat(
        AC_BIND_005,
        TypedResult.success<unknown, string>(value).bind(tf).equals(tf(value)),
      );
    }
    for (const r of [
      TypedResult.success<unknown, string>(sample(t, 1)),
      TypedResult.success<unknown, string>(sample(t, 10)),
      TypedResult.failure<unknown, string>("e"),
    ]) {
      expectThat(
        AC_BIND_005,
        r.bind((x) => TypedResult.success<unknown, string>(x)).equals(r),
      );
      expectThat(
        AC_BIND_005,
        r
          .bind(tf)
          .bind(tg)
          .equals(r.bind((x) => tf(x).bind(tg))),
      );
    }
  });
});
