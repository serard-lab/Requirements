import pytest
from result import IResult, Result, TypedResult, ValidatedResult
from result_requirements.ids_g import AC_STATE_001
from samples import Kind, error, every_kind, expect_that, sample


@pytest.mark.rac(AC_STATE_001.id)
def test_ac_state_001() -> None:
    def check(t: Kind, e: Kind) -> None:
        results: list[IResult] = [
            Result.success(),
            Result.failure(),
            ValidatedResult.success(sample(t)),
            ValidatedResult.failure(error()),
            TypedResult.success(sample(t)),
            TypedResult.failure(sample(e)),
        ]
        states = [result.is_success for result in results]
        expect_that(AC_STATE_001, states == [True, False, True, False, True, False])
        expect_that(
            AC_STATE_001,
            all(result.is_failure == (not result.is_success) for result in results),
        )

    for t, e in every_kind(2):
        check(t, e)
