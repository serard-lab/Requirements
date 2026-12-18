import { test } from "vitest";
import { AC_BUILD_002 } from "@rac-local/builder-requirements";

test(AC_BUILD_002.id, () => {
  throw new Error(AC_BUILD_002.failure);
});
