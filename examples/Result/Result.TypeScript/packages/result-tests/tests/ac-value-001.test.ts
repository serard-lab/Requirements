import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_VALUE_001 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  sample,
  thrown,
  withEverySample,
} from "./samples.ts";

test(AC_VALUE_001.id, async () => {
  await withEverySample(1, (t) => {
    const value = sample(t);
    expectThat(
      AC_VALUE_001,
      ValidatedResult.success(value).valueOrThrow() === value,
    );
    expectThat(
      AC_VALUE_001,
      TypedResult.success<unknown, string>(value).valueOrThrow() === value,
    );
    expectThat(
      AC_VALUE_001,
      thrown(() => ValidatedResult.failure(error()).valueOrThrow()) instanceof
        Error,
    );
    // The message of a typed failure names its error.
    const cause = new Error("boom");
    const caught = thrown(() =>
      TypedResult.failure<unknown, Error>(cause).valueOrThrow(),
    );
    expectThat(
      AC_VALUE_001,
      caught instanceof Error && caught.message.includes(String(cause)),
    );
  });
});
