import { test } from "vitest";
import { ValidatedResult, ValidationError } from "@rac-local/result";
import { AC_STATE_006 } from "@rac-local/result-requirements";
import { expectThat } from "./samples.ts";

test(AC_STATE_006.id, async () => {
  // JavaScript runs a program on one thread: the readers that share a result are 500 tasks, which interleave.
  const success = ValidatedResult.success("hello");
  const failure = ValidatedResult.failure<string>(
    new ValidationError("err", ["Field"]),
  );
  const reads = await Promise.all(
    Array.from({ length: 500 }, async () => {
      await Promise.resolve();
      return [
        success.valueOrThrow(),
        failure.validationResults.length,
        success.match(
          () => 1,
          () => 2,
        ),
      ].join();
    }),
  );
  expectThat(
    AC_STATE_006,
    reads.every((read) => read === "hello,1,1"),
  );
});
