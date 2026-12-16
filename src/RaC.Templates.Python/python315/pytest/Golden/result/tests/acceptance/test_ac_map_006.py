import pytest

from result_requirements.ids_g import AC_MAP_006


@pytest.mark.rac(AC_MAP_006.id)
def test_ac_map_006() -> None:
    pytest.fail(AC_MAP_006.failure)
