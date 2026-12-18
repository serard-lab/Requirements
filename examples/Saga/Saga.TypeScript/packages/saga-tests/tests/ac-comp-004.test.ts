import { test } from "vitest";
import { AC_COMP_004 } from "@rac-local/saga-requirements";

// Pending, as in C#: latency measurements in the reference environment, from the second
// rejection to the stock release, with retry. Vitest skips the test.
test.skip(AC_COMP_004.id, () => {
  throw new Error(AC_COMP_004.failure);
});
