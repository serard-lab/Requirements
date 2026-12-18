import { test } from "vitest";
import { AC_SHAPE_001 } from "@rac-local/shapes-requirements";

test(AC_SHAPE_001.id, () => {
  throw new Error(AC_SHAPE_001.failure);
});
