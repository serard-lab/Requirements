from collections.abc import Sequence

import pytest
from result import TypedResult, ValidationError
from result_requirements.ids_g import AC_RECOVER_001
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


@pytest.mark.rac(AC_RECOVER_001.id)
def test_ac_recover_001() -> None:
    def check(t: Kind, e: Kind) -> None:
        fallback = sample(t, 7)
        seen: list[Sequence[ValidationError]] = []

        def recovery(errors: Sequence[ValidationError]) -> Sample:
            seen.append(errors)
            return fallback

        expect_that(AC_RECOVER_001, failed().recover(recovery) == ok(fallback))
        expect_that(AC_RECOVER_001, seen == [(error(),)])
        success = ok(sample(t))
        expect_that(
            AC_RECOVER_001, success.recover(recovery) == success and len(seen) == 1
        )

        typed_error = sample(e)
        typed_seen: list[Sample] = []

        def typed_recovery(x: Sample) -> Sample:
            typed_seen.append(x)
            return fallback

        expect_that(
            AC_RECOVER_001,
            typed_failed(typed_error).recover(typed_recovery)
            == TypedResult.success(fallback),
        )
        typed_success: TypedResult[Sample, Sample] = TypedResult.success(sample(t))
        expect_that(
            AC_RECOVER_001, typed_success.recover(typed_recovery) == typed_success
        )
        expect_that(AC_RECOVER_001, typed_seen == [typed_error])

    for t, e in every_kind(2):
        check(t, e)
