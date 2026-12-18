import { test } from "vitest";
import {
  TypedResult,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import { AC_TAP_002 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  same,
  sameErrors,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_TAP_002.id, async () => {
  await withEverySample(1, (t) => {
    const failure = error();
    const seen: (readonly ValidationError[])[] = [];
    const add = (errors: readonly ValidationError[]) => {
      seen.push(errors);
    };
    const validatedFailure = ValidatedResult.failure<unknown>(failure);
    expectThat(
      AC_TAP_002,
      same(validatedFailure.tapError(add), validatedFailure),
    );
    const success = ValidatedResult.success<unknown>(sample(t));
    expectThat(AC_TAP_002, same(success.tapError(add), success));
    expectThat(
      AC_TAP_002,
      seen.length === 1 && sameErrors(seen[0]!, [failure]),
    );

    const typedSeen: string[] = [];
    const typedAdd = (x: string) => {
      typedSeen.push(x);
    };
    const typedFailure = TypedResult.failure<unknown, string>("e");
    expectThat(
      AC_TAP_002,
      typedFailure.tapError(typedAdd).equals(typedFailure),
    );
    const typedSuccess = TypedResult.success<unknown, string>(sample(t));
    expectThat(
      AC_TAP_002,
      typedSuccess.tapError(typedAdd).equals(typedSuccess),
    );
    expectThat(AC_TAP_002, typedSeen.join() === "e");
  });
});
