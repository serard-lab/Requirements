import { test } from "vitest";
import {
  Result,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import { AC_COMBINE_003 } from "@rac-local/result-requirements";
import { error, expectThat, sameErrors } from "./samples.ts";

test(AC_COMBINE_003.id, async () => {
  const merged = Result.combine2(
    ValidatedResult.failure<number>(error(1)),
    ValidatedResult.failure<string>(error(2)),
  );
  const expected = [error(1), error(2)];
  expectThat(
    AC_COMBINE_003,
    sameErrors(merged.map(([first]) => first).validationResults, expected),
  );
  expectThat(
    AC_COMBINE_003,
    sameErrors(
      merged.bind(([first]) => ValidatedResult.success(first))
        .validationResults,
      expected,
    ),
  );
  const seen: (readonly ValidationError[])[] = [];
  merged.recover((errors) => {
    seen.push(errors);
    return [0, ""];
  });
  merged.tapError((errors) => {
    seen.push(errors);
  });
  merged.valueOrElse((errors) => {
    seen.push(errors);
    return [0, ""];
  });
  expectThat(
    AC_COMBINE_003,
    seen.length === 3 && seen.every((errors) => sameErrors(errors, expected)),
  );
});
