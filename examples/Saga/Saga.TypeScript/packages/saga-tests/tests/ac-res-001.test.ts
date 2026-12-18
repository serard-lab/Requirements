import { test } from "vitest";
import { OrderPlaced, ReserveStock } from "@rac-local/saga";
import { AC_RES_001 } from "@rac-local/saga-requirements";
import { create, expectThat, is, order, scopes } from "./samples.ts";

test(AC_RES_001.id, () => {
  for (const retry of scopes) {
    const saga = create(retry);
    const placed = new OrderPlaced(order, "E1");
    expectThat(AC_RES_001, is(saga.handle(placed), new ReserveStock(order)));
    expectThat(AC_RES_001, saga.handle(placed) === undefined);
  }
});
