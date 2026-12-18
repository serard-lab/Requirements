import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_BIND_002 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  sameErrors,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_BIND_002.id, async () => {
  await withEverySample(2, (u, e) => {
    let calls = 0;
    const failure = error();
    const validated = ValidatedResult.failure<string>(failure).bind(() => {
      calls++;
      return ValidatedResult.success(sample(u));
    });
    expectThat(
      AC_BIND_002,
      validated.isFailure && sameErrors(validated.validationResults, [failure]),
    );
    const typedError = sample(e);
    const typed = TypedResult.failure<string, unknown>(typedError).bind(() => {
      calls++;
      return TypedResult.success(sample(u));
    });
    expectThat(AC_BIND_002, typed.equals(TypedResult.failure(typedError)));
    expectThat(AC_BIND_002, calls === 0);
  });
});
