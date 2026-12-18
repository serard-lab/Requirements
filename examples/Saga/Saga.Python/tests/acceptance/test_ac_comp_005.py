import pytest
from saga_requirements.ids_g import AC_COMP_005


@pytest.mark.rac(AC_COMP_005.id)
@pytest.mark.skip(
    reason="pending: a durable stock store, restart and broker redelivery harness"
)
def test_ac_comp_005() -> None:
    pytest.fail(AC_COMP_005.failure)
