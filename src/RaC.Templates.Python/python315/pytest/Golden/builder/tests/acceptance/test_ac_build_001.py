import pytest
from builder_requirements.ids_g import AC_BUILD_001


@pytest.mark.rac(AC_BUILD_001.id)
def test_ac_build_001() -> None:
    pytest.fail(AC_BUILD_001.failure)
