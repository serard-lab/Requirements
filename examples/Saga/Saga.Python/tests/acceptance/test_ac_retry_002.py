import pytest
from saga import PaymentRejected, ReleaseStock, RequestPayment
from saga_requirements.ids_g import AC_RETRY_002
from samples import ORDER, awaiting_payment, expect_that


@pytest.mark.rac(AC_RETRY_002.id)
def test_ac_retry_002() -> None:
    # The switch controls the retry feature, so its checks run only where it is on.
    saga = awaiting_payment(True)
    expect_that(
        AC_RETRY_002,
        saga.handle(PaymentRejected(ORDER, "E7", 1)) == RequestPayment(ORDER, 2),
    )
    expect_that(AC_RETRY_002, saga.handle(PaymentRejected(ORDER, "E8", 1)) is None)
    expect_that(
        AC_RETRY_002,
        saga.handle(PaymentRejected(ORDER, "E9", 2)) == ReleaseStock(ORDER),
    )
    expect_that(AC_RETRY_002, saga.handle(PaymentRejected(ORDER, "E10", 2)) is None)
