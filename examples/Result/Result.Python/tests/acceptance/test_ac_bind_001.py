import pytest
from result import ValidatedResult
from result_requirements.ids_g import AC_BIND_001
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


@pytest.mark.rac(AC_BIND_001.id)
def test_ac_bind_001() -> None:
    def check(t: Kind, u: Kind) -> None:
        value = sample(t)
        following = ok(sample(u, 7))
        stop = failed(2)
        expect_that(AC_BIND_001, ok(value).bind(lambda _: following) == following)
        expect_that(AC_BIND_001, ok(value).bind(lambda _: stop) == stop)
        received: list[Sample] = []

        def binder(x: Sample) -> ValidatedResult[Sample]:
            received.append(x)
            return following

        ok(value).bind(binder)
        expect_that(AC_BIND_001, received == [value])

        typed = typed_ok(value)
        expect_that(
            AC_BIND_001,
            typed.bind(lambda _: typed_ok(sample(u, 7))) == typed_ok(sample(u, 7)),
        )
        expect_that(
            AC_BIND_001,
            typed.bind(lambda _: typed_failed("stop")) == typed_failed("stop"),
        )

    for t, u in every_kind(2):
        check(t, u)
