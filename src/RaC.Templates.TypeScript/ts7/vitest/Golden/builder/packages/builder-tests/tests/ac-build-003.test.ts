import { test } from "vitest";
import { AC_BUILD_003 } from "@rac-local/builder-requirements";

test(AC_BUILD_003.id, () => {
  throw new Error(AC_BUILD_003.failure);
});
