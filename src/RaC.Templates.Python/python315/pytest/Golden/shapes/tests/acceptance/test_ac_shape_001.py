import pytest
from shapes_requirements.ids_g import AC_SHAPE_001


@pytest.mark.rac(AC_SHAPE_001.id)
def test_ac_shape_001() -> None:
    pytest.fail(AC_SHAPE_001.failure)
