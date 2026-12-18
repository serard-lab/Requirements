import { test } from "vitest";
import { ValidatedResult, ValidationError } from "@rac-local/result";
import { AC_ENSURE_002 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  sameErrors,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_ENSURE_002.id, async () => {
  await withEverySample(1, (t) => {
    const value = sample(t);
    const success = ValidatedResult.success<unknown>(value);
    const rejected = success.ensure(
      () => false,
      () => error(9),
    );
    expectThat(
      AC_ENSURE_002,
      rejected.isFailure && sameErrors(rejected.validationResults, [error(9)]),
    );
    const computed = success.ensureFromValue(
      () => false,
      (v) => new ValidationError(`rejected ${String(v)}`, ["Value"]),
    );
    expectThat(
      AC_ENSURE_002,
      computed.isFailure &&
        sameErrors(computed.validationResults, [
          new ValidationError(`rejected ${String(value)}`, ["Value"]),
        ]),
    );
  });
});
