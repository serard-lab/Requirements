import { test } from "vitest";
import { AC_LIBRARY_001 } from "@rac-local/library-requirements";

test(AC_LIBRARY_001.id, () => {
  throw new Error(AC_LIBRARY_001.failure);
});
