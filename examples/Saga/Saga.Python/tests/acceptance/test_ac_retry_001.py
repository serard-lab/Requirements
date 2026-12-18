import pytest
from saga import PaymentRejected, RequestPayment
from saga_requirements.ids_g import AC_RETRY_001
from samples import ORDER, awaiting_payment, expect_that


@pytest.mark.rac(AC_RETRY_001.id)
def test_ac_retry_001() -> None:
    # The switch controls the retry feature, so its checks run only where it is on.
    saga = awaiting_payment(True)
    first = PaymentRejected(ORDER, "E7", 1)
    expect_that(AC_RETRY_001, saga.handle(first) == RequestPayment(ORDER, 2))
    expect_that(AC_RETRY_001, saga.handle(first) is None)
