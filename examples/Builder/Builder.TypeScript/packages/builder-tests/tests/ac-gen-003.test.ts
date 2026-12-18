import { test } from "vitest";
import { OrderBuilder } from "./targets.builder.g.ts";
import { OrderLine } from "./targets.ts";
import { expectThat } from "./samples.ts";
import { AC_GEN_003 } from "@rac-local/builder-requirements";

test(AC_GEN_003.id, async () => {
  const line = (sku: string, quantity?: number) => {
    const made = new OrderLine();
    made.sku = sku;
    if (quantity !== undefined) made.quantity = quantity;
    return made;
  };
  const given = line("GIVEN", 5);
  const order = (
    await new OrderBuilder()
      .withLine((built) => built.withSku("A").withQuantity(1))
      .withLine(given)
      .withExtra("gift", (built) => built.withSku("G"))
      .buildAsync()
  )
    .valueOrThrow()
    .resolved();
  // The given lines come before the built ones.
  expectThat(
    AC_GEN_003,
    order.lines?.map((item) => item.sku).join() === "GIVEN,A" &&
      order.lines[0] === given,
  );
  expectThat(
    AC_GEN_003,
    order.extras?.size === 1 && order.extras.get("gift")?.sku === "G",
  );

  // A bulk configuration replaces the lines added before it.
  const replaced = (
    await new OrderBuilder()
      .withLine((built) => built.withSku("dropped"))
      .withLines((lines) =>
        lines.addConfigured((built) => built.withSku("X")).add(line("Y")),
      )
      .withExtras((extras) => extras.with_("k", line("K")))
      .buildAsync()
  )
    .valueOrThrow()
    .resolved();
  expectThat(
    AC_GEN_003,
    replaced.lines?.map((item) => item.sku).join() === "Y,X" &&
      replaced.extras?.get("k")?.sku === "K",
  );

  const lines = [given];
  const kept = (await new OrderBuilder().withLines(lines).buildAsync())
    .valueOrThrow()
    .resolved();
  expectThat(AC_GEN_003, kept.lines === lines);
});
