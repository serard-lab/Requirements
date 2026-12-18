import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_MAP_004 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  length,
  same,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_MAP_004.id, async () => {
  await withEverySample(3, (t, u, v) => {
    const f = (x: unknown) => sample(u, length(x) + 1);
    const g = (y: unknown) => sample(v, length(y) + 2);
    for (const r of [
      ValidatedResult.success<unknown>(sample(t)),
      ValidatedResult.failure<unknown>(error()),
    ]) {
      expectThat(
        AC_MAP_004,
        same(
          r.map((x) => x),
          r,
        ),
      );
      expectThat(
        AC_MAP_004,
        same(
          r.map(f).map(g),
          r.map((x) => g(f(x))),
        ),
      );
    }
    for (const r of [
      TypedResult.success<unknown, string>(sample(t)),
      TypedResult.failure<unknown, string>("e"),
    ]) {
      expectThat(AC_MAP_004, r.map((x) => x).equals(r));
      expectThat(
        AC_MAP_004,
        r
          .map(f)
          .map(g)
          .equals(r.map((x) => g(f(x)))),
      );
    }
  });
});
