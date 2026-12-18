import pytest
from result import ValidatedResult, ValidationError
from result_requirements.ids_g import AC_STATE_003
from samples import KINDS, Sample, expect_that


@pytest.mark.rac(AC_STATE_003.id)
def test_ac_state_003() -> None:
    def check() -> None:
        # The result keeps its own copy: what the caller changes afterwards, the result does not see.
        members = ["Field"]
        failure: ValidatedResult[Sample] = ValidatedResult.failure(
            ValidationError("err", members)
        )
        members.append("Other")
        expect_that(
            AC_STATE_003, failure.is_failure and len(failure.validation_results) == 1
        )
        expect_that(
            AC_STATE_003, failure.validation_result == ValidationError("err", ["Field"])
        )
        # A validation error without members is kept too.
        bare: ValidatedResult[Sample] = ValidatedResult.failure(ValidationError("bare"))
        expect_that(AC_STATE_003, bare.validation_result == ValidationError("bare", []))

    for _ in KINDS:
        check()
