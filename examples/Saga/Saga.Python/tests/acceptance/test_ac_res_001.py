import pytest
from saga import OrderPlaced, ReserveStock
from saga_requirements.ids_g import AC_RES_001
from samples import ORDER, SCOPES, create, expect_that


@pytest.mark.rac(AC_RES_001.id)
def test_ac_res_001() -> None:
    for retry in SCOPES:
        saga = create(retry)
        placed = OrderPlaced(ORDER, "E1")
        expect_that(AC_RES_001, saga.handle(placed) == ReserveStock(ORDER))
        expect_that(AC_RES_001, saga.handle(placed) is None)
