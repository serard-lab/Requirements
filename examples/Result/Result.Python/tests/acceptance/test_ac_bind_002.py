import pytest
from result import TypedResult, ValidatedResult
from result_requirements.ids_g import AC_BIND_002
from samples import (
    Kind,
    Sample,
    error,
    every_kind,
    expect_that,
    failed,
    ok,
    sample,
    typed_failed,
)


@pytest.mark.rac(AC_BIND_002.id)
def test_ac_bind_002() -> None:
    def check(u: Kind, e: Kind) -> None:
        calls: list[Sample] = []

        def binder(x: Sample) -> ValidatedResult[Sample]:
            calls.append(x)
            return ok(sample(u))

        def typed_binder(x: Sample) -> TypedResult[Sample, Sample]:
            calls.append(x)
            return TypedResult.success(sample(u))

        validated = failed().bind(binder)
        expect_that(
            AC_BIND_002,
            validated.is_failure and validated.validation_results == (error(),),
        )
        typed_error = sample(e)
        expect_that(
            AC_BIND_002,
            typed_failed(typed_error).bind(typed_binder) == typed_failed(typed_error),
        )
        expect_that(AC_BIND_002, calls == [])

    for u, e in every_kind(2):
        check(u, e)
