import { test } from "vitest";
import { Reference } from "@rac-local/builder";
import { expectThat, kinds, sample, thrown } from "./samples.ts";
import { AC_REF_003 } from "@rac-local/builder-requirements";

test(AC_REF_003.id, async () => {
  for (const kind of kinds) {
    const value = sample(kind);
    for (const reference of [
      Reference.withReference(value),
      Reference.resolvedTo(value),
    ]) {
      expectThat(
        AC_REF_003,
        reference.isResolved && reference.resolved() === value,
      );
      expectThat(
        AC_REF_003,
        thrown(() => reference.resolve(value)) instanceof Error,
      );
    }
  }
});
