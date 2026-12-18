import pytest
from saga import (
    OrderCancelled,
    PaymentRejected,
    ReleaseStock,
    RequestPayment,
    StockReleased,
)
from saga_requirements.ids_g import AC_COMP_002
from samples import ORDER, awaiting_payment, expect_that


@pytest.mark.rac(AC_COMP_002.id)
def test_ac_comp_002() -> None:
    # With retry only, as C#'s IWhenEnabled<RetrySwitch>.
    saga = awaiting_payment(True)
    expect_that(
        AC_COMP_002,
        saga.handle(PaymentRejected(ORDER, "E7", 1)) == RequestPayment(ORDER, 2),
    )
    last = PaymentRejected(ORDER, "E8", 2)
    expect_that(AC_COMP_002, saga.handle(last) == ReleaseStock(ORDER))
    expect_that(AC_COMP_002, saga.handle(last) is None)
    expect_that(AC_COMP_002, saga.handle(StockReleased(ORDER)) == OrderCancelled(ORDER))
    expect_that(AC_COMP_002, saga.handle(StockReleased(ORDER)) is None)
