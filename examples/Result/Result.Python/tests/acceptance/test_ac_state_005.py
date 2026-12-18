import pytest
from result import Result, TypedResult
from result_requirements.ids_g import AC_STATE_005
from samples import Kind, every_kind, expect_that, sample, typed_failed, typed_ok


@pytest.mark.rac(AC_STATE_005.id)
def test_ac_state_005() -> None:
    # Frozen dataclasses compare by value, and hash alike when they are equal.
    expect_that(
        AC_STATE_005,
        Result.success() == Result.success() and Result.failure() == Result.failure(),
    )
    expect_that(AC_STATE_005, Result.success() != Result.failure())
    expect_that(
        AC_STATE_005, len({Result.success(), Result.failure(), Result.success()}) == 2
    )

    def check(t: Kind) -> None:
        expect_that(AC_STATE_005, typed_ok(sample(t, 1)) == typed_ok(sample(t, 1)))
        expect_that(AC_STATE_005, typed_ok(sample(t, 1)) != typed_ok(sample(t, 2)))
        expect_that(AC_STATE_005, typed_failed("e") == TypedResult.failure("e"))
        expect_that(AC_STATE_005, typed_failed("e1") != typed_failed("e2"))
        expect_that(AC_STATE_005, typed_ok(sample(t, 1)) != typed_failed("e"))
        expect_that(
            AC_STATE_005, hash(typed_ok(sample(t, 1))) == hash(typed_ok(sample(t, 1)))
        )

    for (t,) in every_kind(1):
        check(t)
