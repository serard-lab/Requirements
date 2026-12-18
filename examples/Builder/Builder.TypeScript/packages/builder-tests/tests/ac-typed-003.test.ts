import { test } from "vitest";
import { ValidatedResult } from "@rac-local/result";
import { MemberName, ValidationResult } from "@rac-local/builder";
import { Item, TypedProbeBuilder, expectThat } from "./samples.ts";
import { InvalidOperation } from "./targets.ts";
import { AC_TYPED_003 } from "@rac-local/builder-requirements";

test(AC_TYPED_003.id, async () => {
  const validation = new ValidationResult();
  validation.addError(new MemberName("name", Item), new Error("invalid"));
  const exception = new TypedProbeBuilder().untypedException(
    ValidatedResult.success(validation),
  );
  expectThat(
    AC_TYPED_003,
    exception instanceof InvalidOperation && exception.message === "invalid",
  );
});
