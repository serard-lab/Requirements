import { test } from "vitest";
import { AC_MAP_004 } from "@rac-local/result-requirements";

test(AC_MAP_004.id, () => {
  throw new Error(AC_MAP_004.failure);
});
