import { test } from "vitest";
import { ProductBuilder } from "./targets.builder.g.ts";
import {
  StrictProductBuilder,
  expectThat,
  members,
  messages,
  same,
} from "./samples.ts";
import { AC_GEN_004 } from "@rac-local/builder-requirements";

test(AC_GEN_004.id, async () => {
  const built = await new StrictProductBuilder().withPrice(-1).buildAsync();
  expectThat(AC_GEN_004, built.isFailure);
  expectThat(
    AC_GEN_004,
    same(
      messages(built.validationResult),
      "Name is required.",
      "Price is negative.",
      "Prices start at 0.",
    ),
  );
  // A member is named by the generated builder, whatever subclass validates it.
  const type = ProductBuilder.name;
  expectThat(
    AC_GEN_004,
    same(members(built.validationResult), `${type}.name`, `${type}.price`),
  );
  expectThat(
    AC_GEN_004,
    (await new StrictProductBuilder().withName("Pen").withPrice(0).buildAsync())
      .isSuccess,
  );
});
