import { test } from "vitest";
import {
  TypedResult,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import { AC_RECOVER_002 } from "@rac-local/result-requirements";
import { error, expectThat, same, sample, withEverySample } from "./samples.ts";

test(AC_RECOVER_002.id, async () => {
  await withEverySample(1, async (t) => {
    const recovery = (errors: readonly ValidationError[]) =>
      sample(t, errors.length + 10);
    const typedRecovery = (failure: string) => sample(t, failure.length + 10);
    for (const input of [
      ValidatedResult.success<unknown>(sample(t)),
      ValidatedResult.failure<unknown>(error()),
    ]) {
      expectThat(
        AC_RECOVER_002,
        same(
          await input.recoverAsync(async (errors) => recovery(errors)),
          input.recover(recovery),
        ),
      );
    }
    for (const input of [
      TypedResult.success<unknown, string>(sample(t)),
      TypedResult.failure<unknown, string>("e"),
    ]) {
      expectThat(
        AC_RECOVER_002,
        (await input.recoverAsync(async (x) => typedRecovery(x))).equals(
          input.recover(typedRecovery),
        ),
      );
    }
  });
});
