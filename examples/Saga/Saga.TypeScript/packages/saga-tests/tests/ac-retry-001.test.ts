import { test } from "vitest";
import { PaymentRejected, RequestPayment } from "@rac-local/saga";
import { AC_RETRY_001 } from "@rac-local/saga-requirements";
import { awaitingPayment, expectThat, is, order } from "./samples.ts";

test(AC_RETRY_001.id, () => {
  // The switch controls the retry feature, so its checks run only where it is on.
  const saga = awaitingPayment(true);
  const first = new PaymentRejected(order, "E7", 1);
  expectThat(
    AC_RETRY_001,
    is(saga.handle(first), new RequestPayment(order, 2)),
  );
  expectThat(AC_RETRY_001, saga.handle(first) === undefined);
});
