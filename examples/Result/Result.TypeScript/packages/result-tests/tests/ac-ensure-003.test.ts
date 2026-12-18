import { test } from "vitest";
import { ValidatedResult } from "@rac-local/result";
import { AC_ENSURE_003 } from "@rac-local/result-requirements";
import { error, expectThat, kinds, same } from "./samples.ts";

test(AC_ENSURE_003.id, async () => {
  for (const _ of kinds) {
    let calls = 0;
    const predicate = () => {
      calls++;
      return false;
    };
    const failure = ValidatedResult.failure<unknown>(error());
    expectThat(
      AC_ENSURE_003,
      same(
        failure.ensure(predicate, () => error(9)),
        failure,
      ),
    );
    expectThat(
      AC_ENSURE_003,
      same(
        failure.ensureFromValue(predicate, () => error(9)),
        failure,
      ),
    );
    expectThat(AC_ENSURE_003, calls === 0);
  }
});
