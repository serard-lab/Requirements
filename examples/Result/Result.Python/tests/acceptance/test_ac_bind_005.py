import pytest
from result import TypedResult, ValidatedResult
from result_requirements.ids_g import AC_BIND_005
from samples import (
    Kind,
    Sample,
    error,
    every_kind,
    expect_that,
    failed,
    length,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_BIND_005.id)
def test_ac_bind_005() -> None:
    def check(t: Kind) -> None:
        def f(x: Sample) -> ValidatedResult[str]:
            if length(x) % 2 == 0:
                return ValidatedResult.success(f"f{x}")
            return ValidatedResult.failure(error(5))

        def g(y: str) -> ValidatedResult[int]:
            if len(y) > 3:
                return ValidatedResult.success(len(y))
            return ValidatedResult.failure(error(6))

        for number in (1, 10, 100, 1000):
            value = sample(t, number)
            expect_that(AC_BIND_005, ok(value).bind(f) == f(value))
        for validated in (ok(sample(t, 1)), ok(sample(t, 10)), failed()):
            expect_that(
                AC_BIND_005,
                validated.bind(lambda x: ValidatedResult.success(x)) == validated,
            )
            expect_that(
                AC_BIND_005,
                validated.bind(f).bind(g) == validated.bind(lambda x: f(x).bind(g)),
            )

        def tf(x: Sample) -> TypedResult[str, str]:
            if length(x) % 2 == 0:
                return TypedResult.success(f"f{x}")
            return TypedResult.failure("odd")

        def tg(y: str) -> TypedResult[int, str]:
            if len(y) > 3:
                return TypedResult.success(len(y))
            return TypedResult.failure("short")

        for number in (1, 10, 100, 1000):
            value = sample(t, number)
            expect_that(AC_BIND_005, typed_ok(value).bind(tf) == tf(value))
        for typed in (
            typed_ok(sample(t, 1)),
            typed_ok(sample(t, 10)),
            typed_failed("e"),
        ):
            expect_that(
                AC_BIND_005, typed.bind(lambda x: TypedResult.success(x)) == typed
            )
            expect_that(
                AC_BIND_005,
                typed.bind(tf).bind(tg) == typed.bind(lambda x: tf(x).bind(tg)),
            )

    for (t,) in every_kind(1):
        check(t)
