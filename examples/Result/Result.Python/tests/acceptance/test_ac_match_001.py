import pytest
from result import Result
from result_requirements.ids_g import AC_MATCH_001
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


@pytest.mark.rac(AC_MATCH_001.id)
def test_ac_match_001() -> None:
    expect_that(
        AC_MATCH_001,
        Result.success().match_(lambda: "success", lambda: "failure") == "success",
    )
    expect_that(
        AC_MATCH_001,
        Result.failure().match_(lambda: "success", lambda: "failure") == "failure",
    )

    def check(t: Kind, e: Kind) -> None:
        value = sample(t)
        expect_that(
            AC_MATCH_001, ok(value).match_(lambda v: v, lambda _: "failure") == value
        )
        received: object = failed().match_(lambda _: "success", lambda errors: errors)
        expect_that(AC_MATCH_001, received == (error(),))
        expect_that(
            AC_MATCH_001,
            typed_ok(value).match_(lambda v: v, lambda _: "failure") == value,
        )
        typed_error = sample(e)
        expect_that(
            AC_MATCH_001,
            typed_failed(typed_error).match_(lambda _: "success", lambda x: x)
            == typed_error,
        )

    for t, e in every_kind(2):
        check(t, e)
