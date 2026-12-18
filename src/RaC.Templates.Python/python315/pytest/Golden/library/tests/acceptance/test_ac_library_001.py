import pytest
from library_requirements.ids_g import AC_LIBRARY_001


@pytest.mark.rac(AC_LIBRARY_001.id)
def test_ac_library_001() -> None:
    pytest.fail(AC_LIBRARY_001.failure)
