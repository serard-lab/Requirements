import { test } from "vitest";
import {
  OrderCancelled,
  PaymentRejected,
  ReleaseStock,
  StockReleased,
} from "@rac-local/saga";
import { AC_COMP_001 } from "@rac-local/saga-requirements";
import { awaitingPayment, expectThat, is, order } from "./samples.ts";

test(AC_COMP_001.id, () => {
  // Without retry only, as C#'s IWhenDisabled<RetrySwitch>.
  const saga = awaitingPayment(false);
  const last = new PaymentRejected(order, "E7", 1);
  expectThat(AC_COMP_001, is(saga.handle(last), new ReleaseStock(order)));
  expectThat(AC_COMP_001, saga.handle(last) === undefined);
  expectThat(
    AC_COMP_001,
    is(saga.handle(new StockReleased(order)), new OrderCancelled(order)),
  );
  expectThat(AC_COMP_001, saga.handle(new StockReleased(order)) === undefined);
});
