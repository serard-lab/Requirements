import pytest
from saga import OrderPlaced, RequestPayment, StockReserved
from saga_requirements.ids_g import AC_RES_002
from samples import ORDER, SCOPES, create, expect_that


@pytest.mark.rac(AC_RES_002.id)
def test_ac_res_002() -> None:
    for retry in SCOPES:
        saga = create(retry)
        saga.handle(OrderPlaced(ORDER, "E1"))
        reserved = StockReserved(ORDER, "E2")
        expect_that(AC_RES_002, saga.handle(reserved) == RequestPayment(ORDER, 1))
        expect_that(AC_RES_002, saga.handle(reserved) is None)
