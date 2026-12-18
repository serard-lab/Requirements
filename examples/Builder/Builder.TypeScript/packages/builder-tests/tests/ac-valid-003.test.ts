import { test } from "vitest";
import { ValidatedResult } from "@rac-local/result";
import { ValidationResult } from "@rac-local/builder";
import { ProbeBuilder, expectThat } from "./samples.ts";
import { AC_VALID_003 } from "@rac-local/builder-requirements";

test(AC_VALID_003.id, async () => {
  let valid = false;
  const builder = new ProbeBuilder();
  builder.onValidate = () =>
    valid
      ? Promise.resolve(ValidatedResult.success(new ValidationResult()))
      : ProbeBuilder.invalid("not yet");
  expectThat(AC_VALID_003, (await builder.buildAsync()).isFailure);
  valid = true;
  const built = await builder.buildAsync();
  expectThat(
    AC_VALID_003,
    built.isSuccess && built.valueOrThrow().resolved() === "made",
  );
  expectThat(
    AC_VALID_003,
    builder.validations === 2 && builder.instantiations === 1,
  );
});
