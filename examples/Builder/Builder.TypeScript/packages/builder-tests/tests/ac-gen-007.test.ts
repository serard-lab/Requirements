import { test } from "vitest";
import { MoneyBuilder } from "./targets.builder.g.ts";
import { expectThat } from "./samples.ts";
import { AC_GEN_007 } from "@rac-local/builder-requirements";

test(AC_GEN_007.id, async () => {
  const money = (
    await new MoneyBuilder().withAmount(9.5).withCurrency("EUR").buildAsync()
  )
    .valueOrThrow()
    .resolved();
  expectThat(
    AC_GEN_007,
    money.amount === 9.5 && money.currency === "EUR" && money.madeByFactory,
  );
});
