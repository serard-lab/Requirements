import pytest
from result_requirements.ids_g import AC_VALUE_002
from samples import (
    Kind,
    every_kind,
    expect_that,
    failed,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_VALUE_002.id)
def test_ac_value_002() -> None:
    def check(t: Kind) -> None:
        value = sample(t)
        fallback = sample(t, 7)
        expect_that(AC_VALUE_002, ok(value).value_or_default(fallback) == value)
        expect_that(AC_VALUE_002, failed().value_or_default(fallback) == fallback)
        expect_that(AC_VALUE_002, typed_ok(value).value_or_default(fallback) == value)
        expect_that(
            AC_VALUE_002, typed_failed("e").value_or_default(fallback) == fallback
        )

    for (t,) in every_kind(1):
        check(t)
