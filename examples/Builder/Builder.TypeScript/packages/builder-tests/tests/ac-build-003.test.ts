import { test } from "vitest";
import { VisitedObjects } from "@rac-local/builder";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_BUILD_003 } from "@rac-local/builder-requirements";

test(AC_BUILD_003.id, async () => {
  const builder = new ProbeBuilder();
  const reference = builder.reference();
  expectThat(AC_BUILD_003, !reference.isResolved);
  const first = await builder.buildAsync();
  const second = await builder.buildAsync(new VisitedObjects());
  expectThat(
    AC_BUILD_003,
    first.valueOrThrow() === reference && second.valueOrThrow() === reference,
  );
  expectThat(
    AC_BUILD_003,
    builder.validations === 1 && builder.instantiations === 1,
  );
});
