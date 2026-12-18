import { test } from "vitest";
import { TypedProbeBuilder, expectThat } from "./samples.ts";
import { InvalidOperation } from "./targets.ts";
import { AC_TYPED_001 } from "@rac-local/builder-requirements";

test(AC_TYPED_001.id, async () => {
  const builder = new TypedProbeBuilder("invalid", "still invalid");
  const built = await builder.buildResultAsync(new AbortController().signal);
  expectThat(
    AC_TYPED_001,
    built.isFailure &&
      built.error instanceof InvalidOperation &&
      built.error.message === "invalid; still invalid" &&
      builder.instantiations === 0,
  );
});
