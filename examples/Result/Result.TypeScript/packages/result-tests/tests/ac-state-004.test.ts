import { test } from "vitest";
import { TypedResult } from "@rac-local/result";
import { AC_STATE_004 } from "@rac-local/result-requirements";
import { expectThat, sample, withEverySample } from "./samples.ts";

test(AC_STATE_004.id, async () => {
  await withEverySample(2, (_, e) => {
    const error = sample(e);
    const failure = TypedResult.failure(error);
    expectThat(AC_STATE_004, failure.isFailure && failure.error === error);
  });
});
