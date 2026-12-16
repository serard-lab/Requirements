import { test } from "vitest";
import { AC_MAP_001 } from "@rac-local/result-requirements";

test(AC_MAP_001.id, () => {
  throw new Error(AC_MAP_001.failure);
});
