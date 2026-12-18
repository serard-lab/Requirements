import { test } from "vitest";
import { TypedResult } from "@rac-local/result";
import { TypedProbeBuilder, expectThat } from "./samples.ts";
import { AC_TYPED_002 } from "@rac-local/builder-requirements";

test(AC_TYPED_002.id, async () => {
  const builder = new TypedProbeBuilder();
  const built = await builder.buildResultAsync(new AbortController().signal);
  expectThat(
    AC_TYPED_002,
    built.equals(TypedResult.success("typed")) && builder.instantiations === 1,
  );
});
