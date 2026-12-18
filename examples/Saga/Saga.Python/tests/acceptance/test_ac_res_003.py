import pytest
from saga import OrderPlaced, RequestPayment, ReserveStock, StockReserved
from saga_requirements.ids_g import AC_RES_003
from samples import ORDER, SCOPES, create, expect_that


@pytest.mark.rac(AC_RES_003.id)
def test_ac_res_003() -> None:
    for retry in SCOPES:
        saga = create(retry)
        expect_that(
            AC_RES_003, saga.handle(OrderPlaced(ORDER, "E1")) == ReserveStock(ORDER)
        )
        expect_that(AC_RES_003, saga.handle(StockReserved("O99", "E2")) is None)
        expect_that(
            AC_RES_003,
            saga.handle(StockReserved(ORDER, "E3")) == RequestPayment(ORDER, 1),
        )
        expect_that(AC_RES_003, saga.handle(StockReserved(ORDER, "E4")) is None)
