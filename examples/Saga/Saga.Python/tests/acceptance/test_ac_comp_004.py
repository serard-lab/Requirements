import pytest
from saga_requirements.ids_g import AC_COMP_004


@pytest.mark.rac(AC_COMP_004.id)
@pytest.mark.skip(reason="pending: latency measurements in the reference environment")
def test_ac_comp_004() -> None:
    pytest.fail(AC_COMP_004.failure)
