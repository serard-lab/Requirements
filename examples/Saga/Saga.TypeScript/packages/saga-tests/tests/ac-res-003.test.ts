import { test } from "vitest";
import {
  OrderPlaced,
  RequestPayment,
  ReserveStock,
  StockReserved,
} from "@rac-local/saga";
import { AC_RES_003 } from "@rac-local/saga-requirements";
import { create, expectThat, is, order, scopes } from "./samples.ts";

test(AC_RES_003.id, () => {
  for (const retry of scopes) {
    const saga = create(retry);
    expectThat(
      AC_RES_003,
      is(saga.handle(new OrderPlaced(order, "E1")), new ReserveStock(order)),
    );
    expectThat(
      AC_RES_003,
      saga.handle(new StockReserved("O99", "E2")) === undefined,
    );
    expectThat(
      AC_RES_003,
      is(
        saga.handle(new StockReserved(order, "E3")),
        new RequestPayment(order, 1),
      ),
    );
    expectThat(
      AC_RES_003,
      saga.handle(new StockReserved(order, "E4")) === undefined,
    );
  }
});
