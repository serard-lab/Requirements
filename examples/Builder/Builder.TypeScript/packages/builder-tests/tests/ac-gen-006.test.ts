import { test } from "vitest";
import { PointBuilder } from "./targets.builder.g.ts";
import { expectThat } from "./samples.ts";
import { AC_GEN_006 } from "@rac-local/builder-requirements";

test(AC_GEN_006.id, async () => {
  const point = (await new PointBuilder().withX(1).withY(2).buildAsync())
    .valueOrThrow()
    .resolved();
  expectThat(
    AC_GEN_006,
    point.x === 1 && point.y === 2 && point.madeByConstructor,
  );
});
