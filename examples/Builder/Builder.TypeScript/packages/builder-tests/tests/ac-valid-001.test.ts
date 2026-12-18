import { test } from "vitest";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_VALID_001 } from "@rac-local/builder-requirements";

test(AC_VALID_001.id, async () => {
  const builder = new ProbeBuilder();
  builder.onValidate = () => ProbeBuilder.invalid("too short", "not a word");
  const built = await builder.buildAsync();
  expectThat(
    AC_VALID_001,
    built.isFailure &&
      builder.instantiations === 0 &&
      !builder.reference().isResolved,
  );
  // The messages of one member keep their order. A member is named by its class.
  expectThat(
    AC_VALID_001,
    built.validationResult?.errorMessage === "too short; not a word",
  );
  expectThat(
    AC_VALID_001,
    built.validationResult?.memberNames.join() === `${ProbeBuilder.name}.name`,
  );
});
