import pytest
from saga import OrderCancelled, PaymentRejected, ReleaseStock, StockReleased
from saga_requirements.ids_g import AC_COMP_001
from samples import ORDER, awaiting_payment, expect_that


@pytest.mark.rac(AC_COMP_001.id)
def test_ac_comp_001() -> None:
    # Without retry only, as C#'s IWhenDisabled<RetrySwitch>.
    saga = awaiting_payment(False)
    last = PaymentRejected(ORDER, "E7", 1)
    expect_that(AC_COMP_001, saga.handle(last) == ReleaseStock(ORDER))
    expect_that(AC_COMP_001, saga.handle(last) is None)
    expect_that(AC_COMP_001, saga.handle(StockReleased(ORDER)) == OrderCancelled(ORDER))
    expect_that(AC_COMP_001, saga.handle(StockReleased(ORDER)) is None)
