import { test } from "vitest";
import { Result } from "@rac-local/result";
import { AC_TRY_002 } from "@rac-local/result-requirements";
import {
  InvalidOperationError,
  ObjectDisposedError,
  expectThat,
  kinds,
} from "./samples.ts";

test(AC_TRY_002.id, async () => {
  for (const _ of kinds) {
    const thrown = new InvalidOperationError("boom");
    const failure = Result.fromTry(InvalidOperationError, () => {
      throw thrown;
    });
    expectThat(AC_TRY_002, failure.isFailure && failure.error === thrown);
    // A subclass of the expected error is expected too.
    const subclass = new ObjectDisposedError("gone");
    const disposed = Result.fromTry(InvalidOperationError, () => {
      throw subclass;
    });
    expectThat(AC_TRY_002, disposed.error === subclass);
  }
});
