import { test } from "vitest";
import { AC_MAP_003 } from "@rac-local/result-requirements";

test(AC_MAP_003.id, () => {
  throw new Error(AC_MAP_003.failure);
});
