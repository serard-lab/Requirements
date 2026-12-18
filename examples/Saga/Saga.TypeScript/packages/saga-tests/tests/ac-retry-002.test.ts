import { test } from "vitest";
import { PaymentRejected, ReleaseStock, RequestPayment } from "@rac-local/saga";
import { AC_RETRY_002 } from "@rac-local/saga-requirements";
import { awaitingPayment, expectThat, is, order } from "./samples.ts";

test(AC_RETRY_002.id, () => {
  // The switch controls the retry feature, so its checks run only where it is on.
  const saga = awaitingPayment(true);
  expectThat(
    AC_RETRY_002,
    is(
      saga.handle(new PaymentRejected(order, "E7", 1)),
      new RequestPayment(order, 2),
    ),
  );
  expectThat(
    AC_RETRY_002,
    saga.handle(new PaymentRejected(order, "E8", 1)) === undefined,
  );
  expectThat(
    AC_RETRY_002,
    is(
      saga.handle(new PaymentRejected(order, "E9", 2)),
      new ReleaseStock(order),
    ),
  );
  expectThat(
    AC_RETRY_002,
    saga.handle(new PaymentRejected(order, "E10", 2)) === undefined,
  );
});
