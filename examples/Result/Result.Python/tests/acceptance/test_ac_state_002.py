import pytest
from result import TypedResult, ValidatedResult
from result_requirements.ids_g import AC_STATE_002
from samples import Kind, Sample, every_kind, expect_that, sample


@pytest.mark.rac(AC_STATE_002.id)
def test_ac_state_002() -> None:
    def check(t: Kind, _: Kind) -> None:
        value = sample(t)
        validated = ValidatedResult.success(value)
        expect_that(AC_STATE_002, validated.is_success and validated.value == value)
        expect_that(
            AC_STATE_002,
            validated.validation_results == () and validated.validation_result is None,
        )
        typed: TypedResult[Sample, str] = TypedResult.success(value)
        expect_that(AC_STATE_002, typed.is_success and typed.value == value)

    for t, _ in every_kind(2):
        check(t, _)
