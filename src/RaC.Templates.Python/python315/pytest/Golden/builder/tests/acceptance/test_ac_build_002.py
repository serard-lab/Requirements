import pytest
from builder_requirements.ids_g import AC_BUILD_002


@pytest.mark.rac(AC_BUILD_002.id)
def test_ac_build_002() -> None:
    pytest.fail(AC_BUILD_002.failure)
