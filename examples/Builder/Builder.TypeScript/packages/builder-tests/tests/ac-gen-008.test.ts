import { test } from "vitest";
import { LabelBuilder } from "./targets.builder.g.ts";
import { UpperLabelBuilder, expectThat } from "./samples.ts";
import { AC_GEN_008 } from "@rac-local/builder-requirements";

test(AC_GEN_008.id, async () => {
  // TypeScript checks that LabelBuilder is abstract when it compiles: tsc fails if the line below has no error.
  const makeLabelBuilder = () =>
    // @ts-expect-error LabelBuilder is abstract: a subclass makes the label.
    new LabelBuilder();
  void makeLabelBuilder;
  const label = (await new UpperLabelBuilder().withText("hello").buildAsync())
    .valueOrThrow()
    .resolved();
  expectThat(AC_GEN_008, label.text === "HELLO");
});
