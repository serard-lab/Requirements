from collections.abc import Sequence

import pytest
from result import ValidationError
from result_requirements.ids_g import AC_VALUE_003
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


@pytest.mark.rac(AC_VALUE_003.id)
def test_ac_value_003() -> None:
    def check(t: Kind) -> None:
        value = sample(t)
        seen: list[object] = []

        def fallback(errors: Sequence[ValidationError]) -> Sample:
            seen.append(len(errors))
            return sample(t, len(errors) + 10)

        def typed_fallback(failure: str) -> Sample:
            seen.append(failure)
            return sample(t, len(failure) + 10)

        expect_that(AC_VALUE_003, ok(value).value_or_else(fallback) == value)
        expect_that(AC_VALUE_003, failed().value_or_else(fallback) == sample(t, 11))
        expect_that(
            AC_VALUE_003, typed_ok(value).value_or_else(typed_fallback) == value
        )
        expect_that(
            AC_VALUE_003,
            typed_failed("ee").value_or_else(typed_fallback) == sample(t, 12),
        )
        expect_that(AC_VALUE_003, seen == [1, "ee"])

    for (t,) in every_kind(1):
        check(t)
