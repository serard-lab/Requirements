import pytest
from result import Result, ValidatedResult
from result_requirements.ids_g import AC_COMBINE_001
from samples import expect_that


@pytest.mark.rac(AC_COMBINE_001.id)
def test_ac_combine_001() -> None:
    def s(value: int) -> ValidatedResult[int]:
        return ValidatedResult.success(value)

    pair = Result.combine2(s(1), ValidatedResult.success("two"))
    expect_that(AC_COMBINE_001, pair.is_success and pair.value == (1, "two"))
    expect_that(AC_COMBINE_001, Result.combine3(s(1), s(2), s(3)).value == (1, 2, 3))
    expect_that(
        AC_COMBINE_001, Result.combine4(s(1), s(2), s(3), s(4)).value == (1, 2, 3, 4)
    )
    expect_that(
        AC_COMBINE_001,
        Result.combine5(s(1), s(2), s(3), s(4), s(5)).value == (1, 2, 3, 4, 5),
    )
    six = Result.combine6(s(1), s(2), s(3), s(4), s(5), s(6))
    expect_that(AC_COMBINE_001, six.value == (1, 2, 3, 4, 5, 6))
    seven = Result.combine7(s(1), s(2), s(3), s(4), s(5), s(6), s(7))
    expect_that(AC_COMBINE_001, seven.value == (1, 2, 3, 4, 5, 6, 7))
