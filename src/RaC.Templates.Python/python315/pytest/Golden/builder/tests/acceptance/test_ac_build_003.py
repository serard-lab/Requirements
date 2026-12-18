import pytest
from builder_requirements.ids_g import AC_BUILD_003


@pytest.mark.rac(AC_BUILD_003.id)
def test_ac_build_003() -> None:
    pytest.fail(AC_BUILD_003.failure)
