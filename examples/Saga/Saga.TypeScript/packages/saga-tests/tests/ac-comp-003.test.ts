import { test } from "vitest";
import { AC_COMP_003 } from "@rac-local/saga-requirements";

// Pending, as in C#: latency measurements in the reference environment, from the first
// rejection to the stock release, without retry. Vitest skips the test.
test.skip(AC_COMP_003.id, () => {
  throw new Error(AC_COMP_003.failure);
});
