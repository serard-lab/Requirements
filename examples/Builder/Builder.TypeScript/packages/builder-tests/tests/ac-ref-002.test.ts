import { test } from "vitest";
import { Reference } from "@rac-local/builder";
import { expectThat, kinds, sample, thrown } from "./samples.ts";
import { AC_REF_002 } from "@rac-local/builder-requirements";

test(AC_REF_002.id, async () => {
  for (const kind of kinds) {
    const reference = new Reference<number | string>();
    const value = sample(kind, 1);
    expectThat(AC_REF_002, reference.resolve(value) === reference);
    expectThat(
      AC_REF_002,
      reference.isResolved && reference.tryResolved() === value,
    );
    expectThat(AC_REF_002, reference.resolved() === value);
    const again = thrown(() => reference.resolve(sample(kind, 2)));
    expectThat(
      AC_REF_002,
      again instanceof Error && again.message === "Reference already resolved.",
    );
    expectThat(AC_REF_002, reference.resolved() === value);
    // C#'s ArgumentNullException: a reference cannot hold null or undefined.
    expectThat(
      AC_REF_002,
      thrown(() =>
        new Reference<number | string>().resolve(undefined as never),
      ) instanceof TypeError,
    );
  }
});
