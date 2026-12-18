import { test } from "vitest";
import { Result, TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_MATCH_002 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  sameErrors,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_MATCH_002.id, async () => {
  const of = async (value: unknown): Promise<unknown> => value;
  expectThat(
    AC_MATCH_002,
    (await Result.success().matchAsync(
      () => of("success"),
      () => of("failure"),
    )) === "success",
  );
  expectThat(
    AC_MATCH_002,
    (await Result.failure().matchAsync(
      () => of("success"),
      () => of("failure"),
    )) === "failure",
  );

  await withEverySample(2, async (t, e) => {
    const value = sample(t);
    expectThat(
      AC_MATCH_002,
      (await ValidatedResult.success(value).matchAsync(of, () =>
        of("failure"),
      )) === value,
    );
    const failure = error();
    const received = await ValidatedResult.failure(failure).matchAsync(
      () => of("success"),
      of,
    );
    expectThat(
      AC_MATCH_002,
      Array.isArray(received) && sameErrors(received, [failure]),
    );

    expectThat(
      AC_MATCH_002,
      (await TypedResult.success(value).matchAsync(of, () => of("failure"))) ===
        value,
    );
    const typedError = sample(e);
    expectThat(
      AC_MATCH_002,
      (await TypedResult.failure(typedError).matchAsync(
        () => of("success"),
        of,
      )) === typedError,
    );
  });
});
