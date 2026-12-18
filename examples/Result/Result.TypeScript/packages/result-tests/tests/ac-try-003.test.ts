import { test } from "vitest";
import { Result } from "@rac-local/result";
import { AC_TRY_003 } from "@rac-local/result-requirements";
import {
  ArgumentError,
  InvalidOperationError,
  expectThat,
  kinds,
  thrown,
} from "./samples.ts";

test(AC_TRY_003.id, async () => {
  for (const _ of kinds) {
    const other = new ArgumentError("unexpected");
    const caught = thrown(() =>
      Result.fromTry(InvalidOperationError, () => {
        throw other;
      }),
    );
    expectThat(AC_TRY_003, caught === other);
  }
});
