import { test } from "vitest";
import { AC_COMP_006 } from "@rac-local/saga-requirements";

// Pending, as in C#: an independent model interpreter and a portable corpus of replays, to
// replay the compensation. Vitest skips the test.
test.skip(AC_COMP_006.id, () => {
  throw new Error(AC_COMP_006.failure);
});
