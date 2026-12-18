import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_MAP_002 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  sameErrors,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_MAP_002.id, async () => {
  await withEverySample(2, (u, e) => {
    let calls = 0;
    const mapper = () => {
      calls++;
      return sample(u);
    };
    const failure = error();
    const validated = ValidatedResult.failure<string>(failure).map(mapper);
    expectThat(
      AC_MAP_002,
      validated.isFailure && sameErrors(validated.validationResults, [failure]),
    );
    const typedError = sample(e);
    expectThat(
      AC_MAP_002,
      TypedResult.failure<string, unknown>(typedError)
        .map(mapper)
        .equals(TypedResult.failure(typedError)),
    );
    expectThat(AC_MAP_002, calls === 0);
  });
});
