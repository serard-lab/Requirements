import pytest

from result_requirements.ids_g import AC_MAP_002


@pytest.mark.rac(AC_MAP_002.id)
def test_ac_map_002() -> None:
    pytest.fail(AC_MAP_002.failure)
