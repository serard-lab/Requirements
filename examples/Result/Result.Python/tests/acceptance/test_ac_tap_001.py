import pytest
from result_requirements.ids_g import AC_TAP_001
from samples import (
    Kind,
    Sample,
    every_kind,
    expect_that,
    failed,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_TAP_001.id)
def test_ac_tap_001() -> None:
    def check(t: Kind) -> None:
        value = sample(t)
        seen: list[Sample] = []
        success = ok(value)
        expect_that(AC_TAP_001, success.tap(seen.append) == success)
        failure = failed()
        expect_that(AC_TAP_001, failure.tap(seen.append) == failure)
        typed_success = typed_ok(value)
        expect_that(AC_TAP_001, typed_success.tap(seen.append) == typed_success)
        typed_failure = typed_failed("e")
        expect_that(AC_TAP_001, typed_failure.tap(seen.append) == typed_failure)
        expect_that(AC_TAP_001, seen == [value, value])

    for (t,) in every_kind(1):
        check(t)
