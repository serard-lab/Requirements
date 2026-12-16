import pytest

from result_requirements.ids_g import AC_MAP_005


@pytest.mark.rac(AC_MAP_005.id)
def test_ac_map_005() -> None:
    pytest.fail(AC_MAP_005.failure)
