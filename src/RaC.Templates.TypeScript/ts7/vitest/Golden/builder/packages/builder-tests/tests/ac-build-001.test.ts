import { test } from "vitest";
import { AC_BUILD_001 } from "@rac-local/builder-requirements";

test(AC_BUILD_001.id, () => {
  throw new Error(AC_BUILD_001.failure);
});
