import { test } from "vitest";
import { ValidatedResult } from "@rac-local/result";
import { AC_ENSURE_001 } from "@rac-local/result-requirements";
import { error, expectThat, same, sample, withEverySample } from "./samples.ts";

test(AC_ENSURE_001.id, async () => {
  await withEverySample(1, (t) => {
    const success = ValidatedResult.success<unknown>(sample(t));
    expectThat(
      AC_ENSURE_001,
      same(
        success.ensure(
          () => true,
          () => error(9),
        ),
        success,
      ),
    );
    expectThat(
      AC_ENSURE_001,
      same(
        success.ensureFromValue(
          () => true,
          () => error(9),
        ),
        success,
      ),
    );
  });
});
