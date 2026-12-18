import { test } from "vitest";
import { ProductBuilder } from "./targets.builder.g.ts";
import {
  StrictProductBuilder,
  expectThat,
  members,
  messages,
  same,
} from "./samples.ts";
import { AC_GEN_005 } from "@rac-local/builder-requirements";

test(AC_GEN_005.id, async () => {
  const built = await new StrictProductBuilder()
    .withName("Pen")
    .withTag("a")
    .withTag("")
    .withTag("b")
    .withTag("")
    .buildAsync();
  const type = ProductBuilder.name;
  expectThat(
    AC_GEN_005,
    built.isFailure &&
      same(
        members(built.validationResult),
        `${type}.tags[1]`,
        `${type}.tags[3]`,
      ),
  );
  expectThat(
    AC_GEN_005,
    same(
      messages(built.validationResult),
      "Tag 1 is empty.",
      "Tag 3 is empty.",
    ),
  );
});
