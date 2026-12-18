import { test } from "vitest";
import { MemberName, ValidationResult } from "@rac-local/builder";
import { Item, expectThat, members, messages, same } from "./samples.ts";
import { AC_ERRORS_005 } from "@rac-local/builder-requirements";

test(AC_ERRORS_005.id, async () => {
  // JavaScript runs a program on one thread: the 400 additions are tasks, which interleave.
  const validation = new ValidationResult();
  const range = (count: number) =>
    Array.from({ length: count }, (_, index) => index);
  await Promise.all(
    range(8).flatMap((member) =>
      range(50).map(async (error) => {
        await Promise.resolve();
        validation.addError(
          new MemberName(`m${member}`, Item),
          new Error(`${member}-${error}`),
        );
      }),
    ),
  );
  const merged = validation.toValidationError();
  expectThat(
    AC_ERRORS_005,
    same(
      messages(merged),
      ...range(8).flatMap((member) =>
        range(50).map((error) => `${member}-${error}`),
      ),
    ),
  );
  expectThat(
    AC_ERRORS_005,
    same(
      members(merged),
      ...range(8).map((member) => `${Item.name}.m${member}`),
    ),
  );
});
