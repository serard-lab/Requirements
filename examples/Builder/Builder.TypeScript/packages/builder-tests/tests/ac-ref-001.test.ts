import { test } from "vitest";
import { Reference, ReferenceNotResolvedException } from "@rac-local/builder";
import { expectThat, kinds, thrown } from "./samples.ts";
import { AC_REF_001 } from "@rac-local/builder-requirements";

test(AC_REF_001.id, async () => {
  for (const _ of kinds) {
    for (const reference of [
      new Reference<number | string>(),
      Reference.unresolved<number | string>(),
    ]) {
      expectThat(AC_REF_001, !reference.isResolved);
      expectThat(AC_REF_001, reference.tryResolved() === undefined);
      const caught = thrown(() => reference.resolved());
      expectThat(
        AC_REF_001,
        caught instanceof ReferenceNotResolvedException &&
          caught.message === "Reference not resolved.",
      );
    }
    expectThat(AC_REF_001, Reference.unresolved() !== Reference.unresolved());
  }
});
