import { test } from "vitest";
import {
  TypedResult,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import { AC_RECOVER_001 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  same,
  sameErrors,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_RECOVER_001.id, async () => {
  await withEverySample(2, (t, e) => {
    const fallback = sample(t, 7);
    const failure = error();
    const seen: (readonly ValidationError[])[] = [];
    const recovered = ValidatedResult.failure<unknown>(failure).recover(
      (errors) => {
        seen.push(errors);
        return fallback;
      },
    );
    expectThat(
      AC_RECOVER_001,
      same(recovered, ValidatedResult.success(fallback)),
    );
    expectThat(
      AC_RECOVER_001,
      seen.length === 1 && sameErrors(seen[0]!, [failure]),
    );
    const success = ValidatedResult.success<unknown>(sample(t));
    const kept = success.recover(() => {
      seen.push([]);
      return fallback;
    });
    expectThat(AC_RECOVER_001, same(kept, success) && seen.length === 1);

    const typedError = sample(e);
    const typedSeen: unknown[] = [];
    const typedRecovery = (x: unknown) => {
      typedSeen.push(x);
      return fallback;
    };
    const typedRecovered = TypedResult.failure<unknown, unknown>(
      typedError,
    ).recover(typedRecovery);
    expectThat(
      AC_RECOVER_001,
      typedRecovered.equals(TypedResult.success(fallback)),
    );
    const typedSuccess = TypedResult.success<unknown, unknown>(sample(t));
    expectThat(
      AC_RECOVER_001,
      typedSuccess.recover(typedRecovery).equals(typedSuccess),
    );
    expectThat(
      AC_RECOVER_001,
      typedSeen.length === 1 && typedSeen[0] === typedError,
    );
  });
});
