import { test } from "vitest";
import { AC_COMP_005 } from "@rac-local/saga-requirements";

// Pending, as in C#: a durable stock store, a restart and a broker that delivers again, to
// check that the release survives a crash after its commit. Vitest skips the test.
test.skip(AC_COMP_005.id, () => {
  throw new Error(AC_COMP_005.failure);
});
