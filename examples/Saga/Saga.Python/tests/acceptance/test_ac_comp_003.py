import pytest
from saga_requirements.ids_g import AC_COMP_003


@pytest.mark.rac(AC_COMP_003.id)
@pytest.mark.skip(reason="pending: latency measurements in the reference environment")
def test_ac_comp_003() -> None:
    pytest.fail(AC_COMP_003.failure)
