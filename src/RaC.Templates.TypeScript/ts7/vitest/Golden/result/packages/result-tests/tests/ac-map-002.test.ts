import { test } from "vitest";
import { AC_MAP_002 } from "@rac-local/result-requirements";

test(AC_MAP_002.id, () => {
  throw new Error(AC_MAP_002.failure);
});
