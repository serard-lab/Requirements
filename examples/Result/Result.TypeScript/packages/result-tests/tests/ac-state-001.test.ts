import { test } from "vitest";
import {
  Result,
  TypedResult,
  ValidatedResult,
  type IResult,
} from "@rac-local/result";
import { AC_STATE_001 } from "@rac-local/result-requirements";
import { error, expectThat, sample, withEverySample } from "./samples.ts";

test(AC_STATE_001.id, async () => {
  await withEverySample(2, (t, e) => {
    const all: IResult[] = [
      Result.success(),
      Result.failure(),
      ValidatedResult.success(sample(t)),
      ValidatedResult.failure(error()),
      TypedResult.success(sample(t)),
      TypedResult.failure(sample(e)),
    ];
    expectThat(
      AC_STATE_001,
      all.map((result) => result.isSuccess).join() ===
        "true,false,true,false,true,false",
    );
    expectThat(
      AC_STATE_001,
      all.every((result) => result.isFailure === !result.isSuccess),
    );
  });
});
