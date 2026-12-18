import pytest
from result import Result, TypedResult
from result_requirements.ids_g import AC_TRY_001
from samples import InvalidOperationError, Kind, every_kind, expect_that, sample


@pytest.mark.rac(AC_TRY_001.id)
def test_ac_try_001() -> None:
    def check(t: Kind) -> None:
        value = sample(t)
        result = Result.from_try(InvalidOperationError, lambda: value)
        expect_that(AC_TRY_001, result == TypedResult.success(value))

    for (t,) in every_kind(1):
        check(t)
