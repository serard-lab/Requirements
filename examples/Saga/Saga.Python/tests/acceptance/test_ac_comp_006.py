import pytest
from saga_requirements.ids_g import AC_COMP_006


@pytest.mark.rac(AC_COMP_006.id)
@pytest.mark.skip(
    reason="pending: an independent model interpreter and a portable replay corpus"
)
def test_ac_comp_006() -> None:
    pytest.fail(AC_COMP_006.failure)
