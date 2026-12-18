import pytest
from result_requirements.ids_g import AC_MAP_004
from samples import (
    Kind,
    Sample,
    every_kind,
    expect_that,
    failed,
    length,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_MAP_004.id)
def test_ac_map_004() -> None:
    def check(t: Kind, u: Kind, v: Kind) -> None:
        def f(x: Sample) -> Sample:
            return sample(u, length(x) + 1)

        def g(y: Sample) -> Sample:
            return sample(v, length(y) + 2)

        for validated in (ok(sample(t)), failed()):
            expect_that(AC_MAP_004, validated.map(lambda x: x) == validated)
            expect_that(
                AC_MAP_004, validated.map(f).map(g) == validated.map(lambda x: g(f(x)))
            )
        for typed in (typed_ok(sample(t)), typed_failed("e")):
            expect_that(AC_MAP_004, typed.map(lambda x: x) == typed)
            expect_that(AC_MAP_004, typed.map(f).map(g) == typed.map(lambda x: g(f(x))))

    for t, u, v in every_kind(3):
        check(t, u, v)
