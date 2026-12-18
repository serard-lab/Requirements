import { test } from "vitest";
import { ValidatedResult, ValidationError } from "@rac-local/result";
import { AC_STATE_003 } from "@rac-local/result-requirements";
import { expectThat, kinds } from "./samples.ts";

test(AC_STATE_003.id, async () => {
  for (const _ of kinds) {
    // The result keeps its own copy: what the caller changes afterwards, the result does not see.
    const members = ["Field"];
    const failure = ValidatedResult.failure(
      new ValidationError("err", members),
    );
    members.push("Other");
    expectThat(
      AC_STATE_003,
      failure.isFailure && failure.validationResults.length === 1,
    );
    expectThat(
      AC_STATE_003,
      failure.validationResult?.errorMessage === "err" &&
        failure.validationResult.memberNames.join() === "Field",
    );
    // A validation error without members is kept too.
    const bare = ValidatedResult.failure(new ValidationError("bare"));
    expectThat(
      AC_STATE_003,
      bare.isFailure &&
        bare.validationResult?.errorMessage === "bare" &&
        bare.validationResult.memberNames.length === 0,
    );
  }
});
