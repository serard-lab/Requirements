from collections.abc import Sequence

import pytest
from result import ValidationError
from result_requirements.ids_g import AC_TAP_002
from samples import (
    Kind,
    error,
    every_kind,
    expect_that,
    failed,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_TAP_002.id)
def test_ac_tap_002() -> None:
    def check(t: Kind) -> None:
        seen: list[Sequence[ValidationError]] = []
        failure = failed()
        expect_that(AC_TAP_002, failure.tap_error(seen.append) == failure)
        success = ok(sample(t))
        expect_that(AC_TAP_002, success.tap_error(seen.append) == success)
        expect_that(AC_TAP_002, seen == [(error(),)])

        typed_seen: list[str] = []
        typed_failure = typed_failed("e")
        expect_that(
            AC_TAP_002, typed_failure.tap_error(typed_seen.append) == typed_failure
        )
        typed_success = typed_ok(sample(t))
        expect_that(
            AC_TAP_002, typed_success.tap_error(typed_seen.append) == typed_success
        )
        expect_that(AC_TAP_002, typed_seen == ["e"])

    for (t,) in every_kind(1):
        check(t)
