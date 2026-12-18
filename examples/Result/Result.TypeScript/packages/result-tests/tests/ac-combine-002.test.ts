import { test } from "vitest";
import {
  Result,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import { AC_COMBINE_002 } from "@rac-local/result-requirements";
import { error, expectThat, sameErrors } from "./samples.ts";

test(AC_COMBINE_002.id, async () => {
  // Every pattern of failures for each arity: the errors are those of the failed inputs, in the order of the inputs.
  const combined = (
    inputs: ValidatedResult<number>[],
  ): readonly ValidationError[] => {
    const [a, b, c, d, e, f, g] = inputs as [
      ValidatedResult<number>,
      ...ValidatedResult<number>[],
    ] &
      Record<number, ValidatedResult<number>>;
    switch (inputs.length) {
      case 2:
        return Result.combine2(a, b!).validationResults;
      case 3:
        return Result.combine3(a, b!, c!).validationResults;
      case 4:
        return Result.combine4(a, b!, c!, d!).validationResults;
      case 5:
        return Result.combine5(a, b!, c!, d!, e!).validationResults;
      case 6:
        return Result.combine6(a, b!, c!, d!, e!, f!).validationResults;
      default:
        return Result.combine7(a, b!, c!, d!, e!, f!, g!).validationResults;
    }
  };
  for (let arity = 2; arity <= 7; arity++) {
    for (let pattern = 1; pattern < 1 << arity; pattern++) {
      const inputs = Array.from({ length: arity }, (_, index) =>
        (pattern & (1 << index)) !== 0
          ? ValidatedResult.failure<number>(error(index + 1))
          : ValidatedResult.success(index),
      );
      const expected = inputs.flatMap((input) => input.validationResults);
      expectThat(AC_COMBINE_002, sameErrors(combined(inputs), expected));
    }
  }
  const first = Result.combine2(
    ValidatedResult.failure<number>(error(1)),
    ValidatedResult.failure<number>(error(2)),
  );
  expectThat(
    AC_COMBINE_002,
    first.isFailure &&
      first.validationResult !== undefined &&
      sameErrors([first.validationResult], [error(1)]),
  );
});
