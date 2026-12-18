import pytest
from result import ValidationError
from result_requirements.ids_g import AC_ENSURE_002
from samples import Kind, error, every_kind, expect_that, ok, sample


@pytest.mark.rac(AC_ENSURE_002.id)
def test_ac_ensure_002() -> None:
    def check(t: Kind) -> None:
        value = sample(t)
        success = ok(value)
        rejected = success.ensure(lambda _: False, lambda: error(9))
        expect_that(
            AC_ENSURE_002,
            rejected.is_failure and rejected.validation_results == (error(9),),
        )
        computed = success.ensure_from_value(
            lambda _: False, lambda v: ValidationError(f"rejected {v}", ["Value"])
        )
        expected = (ValidationError(f"rejected {value}", ["Value"]),)
        expect_that(
            AC_ENSURE_002,
            computed.is_failure and computed.validation_results == expected,
        )

    for (t,) in every_kind(1):
        check(t)
