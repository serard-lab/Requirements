import pytest

from result_requirements.ids_g import AC_MAP_003


@pytest.mark.rac(AC_MAP_003.id)
def test_ac_map_003() -> None:
    pytest.fail(AC_MAP_003.failure)
