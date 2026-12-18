import pytest
from builder import DictionaryBuilder
from builder_requirements.ids_g import AC_DICT_001
from samples import expect_that


@pytest.mark.rac(AC_DICT_001.id)
def test_ac_dict_001() -> None:
    expect_that(AC_DICT_001, DictionaryBuilder[str, int]().build() == {})
    builder = DictionaryBuilder[str, int]()
    expect_that(
        AC_DICT_001, builder.with_("a", 1).with_("b", 2).with_("a", 3) is builder
    )
    expect_that(AC_DICT_001, builder.build() == {"a": 3, "b": 2})
