import { test } from "vitest";
import { MemberName, ValidationResult } from "@rac-local/builder";
import { Item, expectThat, members, messages, same } from "./samples.ts";
import { InvalidOperation } from "./targets.ts";
import { AC_ERRORS_002 } from "@rac-local/builder-requirements";

test(AC_ERRORS_002.id, async () => {
  const name = new MemberName("name", Item);
  const size = new MemberName("size", Item);
  const validation = new ValidationResult();
  validation.addError(name, new Error("a"));
  // addErrors skips the null and undefined items of a list.
  validation.addErrors(name, [
    new Error("b"),
    null as unknown as Error,
    new InvalidOperation("c"),
  ]);
  expectThat(AC_ERRORS_002, !validation.isSuccess);
  const one = validation.toValidationError();
  expectThat(
    AC_ERRORS_002,
    one.errorMessage === "a; b; c" &&
      one.memberNames.join() === `${Item.name}.name`,
  );

  validation.addErrorPairs([
    [size, new Error("d")],
    [name, new Error("e")],
  ]);
  const both = validation.toValidationError();
  expectThat(AC_ERRORS_002, same(messages(both), "a", "b", "c", "d", "e"));
  expectThat(
    AC_ERRORS_002,
    same(members(both), `${Item.name}.name`, `${Item.name}.size`),
  );
  // Each member keeps its messages in order.
  expectThat(AC_ERRORS_002, both.errorMessage?.includes("a; b; c; e") === true);
});
