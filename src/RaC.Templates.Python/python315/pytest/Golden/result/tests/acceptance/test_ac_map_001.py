import pytest

from result_requirements.ids_g import AC_MAP_001


@pytest.mark.rac(AC_MAP_001.id)
def test_ac_map_001() -> None:
    pytest.fail(AC_MAP_001.failure)
