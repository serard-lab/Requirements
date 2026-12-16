import pytest

from result_requirements.ids_g import AC_MAP_004


@pytest.mark.rac(AC_MAP_004.id)
def test_ac_map_004() -> None:
    pytest.fail(AC_MAP_004.failure)
