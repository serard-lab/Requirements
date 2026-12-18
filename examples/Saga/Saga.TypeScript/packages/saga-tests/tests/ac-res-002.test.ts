import { test } from "vitest";
import { OrderPlaced, RequestPayment, StockReserved } from "@rac-local/saga";
import { AC_RES_002 } from "@rac-local/saga-requirements";
import { create, expectThat, is, order, scopes } from "./samples.ts";

test(AC_RES_002.id, () => {
  for (const retry of scopes) {
    const saga = create(retry);
    saga.handle(new OrderPlaced(order, "E1"));
    const reserved = new StockReserved(order, "E2");
    expectThat(
      AC_RES_002,
      is(saga.handle(reserved), new RequestPayment(order, 1)),
    );
    expectThat(AC_RES_002, saga.handle(reserved) === undefined);
  }
});
