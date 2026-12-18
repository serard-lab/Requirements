import { test } from "vitest";
import {
  OrderCancelled,
  PaymentRejected,
  ReleaseStock,
  RequestPayment,
  StockReleased,
} from "@rac-local/saga";
import { AC_COMP_002 } from "@rac-local/saga-requirements";
import { awaitingPayment, expectThat, is, order } from "./samples.ts";

test(AC_COMP_002.id, () => {
  // With retry only, as C#'s IWhenEnabled<RetrySwitch>.
  const saga = awaitingPayment(true);
  expectThat(
    AC_COMP_002,
    is(
      saga.handle(new PaymentRejected(order, "E7", 1)),
      new RequestPayment(order, 2),
    ),
  );
  const last = new PaymentRejected(order, "E8", 2);
  expectThat(AC_COMP_002, is(saga.handle(last), new ReleaseStock(order)));
  expectThat(AC_COMP_002, saga.handle(last) === undefined);
  expectThat(
    AC_COMP_002,
    is(saga.handle(new StockReleased(order)), new OrderCancelled(order)),
  );
  expectThat(AC_COMP_002, saga.handle(new StockReleased(order)) === undefined);
});
