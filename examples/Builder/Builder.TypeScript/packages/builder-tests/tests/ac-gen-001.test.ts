import { test } from "vitest";
import { ProductBuilder } from "./targets.builder.g.ts";
import { expectThat } from "./samples.ts";
import { AC_GEN_001 } from "@rac-local/builder-requirements";

test(AC_GEN_001.id, async () => {
  const builder = new ProductBuilder();
  expectThat(AC_GEN_001, builder.withName("Pen").withPrice(3) === builder);
  const product = (await builder.buildAsync()).valueOrThrow().resolved();
  expectThat(
    AC_GEN_001,
    product.name === "Pen" &&
      product.price === 3 &&
      product.tags === undefined &&
      product.scores === undefined,
  );
  const empty = (await new ProductBuilder().buildAsync())
    .valueOrThrow()
    .resolved();
  expectThat(AC_GEN_001, empty.name === undefined && empty.price === undefined);
});
