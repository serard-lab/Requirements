import pytest
from result import TypedResult
from result_requirements.ids_g import AC_STATE_004
from samples import Kind, Sample, every_kind, expect_that, sample


@pytest.mark.rac(AC_STATE_004.id)
def test_ac_state_004() -> None:
    def check(_: Kind, e: Kind) -> None:
        error = sample(e)
        failure: TypedResult[Sample, Sample] = TypedResult.failure(error)
        expect_that(AC_STATE_004, failure.is_failure and failure.error == error)

    for _, e in every_kind(2):
        check(_, e)
