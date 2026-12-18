import { test } from "vitest";
import { ProductBuilder } from "./targets.builder.g.ts";
import { expectThat } from "./samples.ts";
import { AC_GEN_002 } from "@rac-local/builder-requirements";

test(AC_GEN_002.id, async () => {
  const product = (
    await new ProductBuilder()
      .withTag("new")
      .withTag("sale")
      .withScore("math", 1)
      .withScore("art", 2)
      .withScore("math", 3)
      .buildAsync()
  )
    .valueOrThrow()
    .resolved();
  expectThat(AC_GEN_002, product.tags?.join() === "new,sale");
  expectThat(
    AC_GEN_002,
    product.scores?.size === 2 &&
      product.scores.get("math") === 3 &&
      product.scores.get("art") === 2,
  );

  const tags = ["kept"];
  const scores = new Map([["kept", 1]]);
  const given = (
    await new ProductBuilder().withTags(tags).withScores(scores).buildAsync()
  )
    .valueOrThrow()
    .resolved();
  expectThat(AC_GEN_002, given.tags === tags && given.scores === scores);
  const configured = (
    await new ProductBuilder()
      .withScores((entries) => entries.with_("x", 9))
      .buildAsync()
  )
    .valueOrThrow()
    .resolved();
  expectThat(
    AC_GEN_002,
    configured.scores?.size === 1 && configured.scores.get("x") === 9,
  );
});
