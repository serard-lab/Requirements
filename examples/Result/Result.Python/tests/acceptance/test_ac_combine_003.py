from collections.abc import Sequence

import pytest
from result import Result, ValidatedResult, ValidationError
from result_requirements.ids_g import AC_COMBINE_003
from samples import error, expect_that


@pytest.mark.rac(AC_COMBINE_003.id)
def test_ac_combine_003() -> None:
    first: ValidatedResult[int] = ValidatedResult.failure(error(1))
    second: ValidatedResult[str] = ValidatedResult.failure(error(2))
    merged = Result.combine2(first, second)
    expected = (error(1), error(2))
    expect_that(
        AC_COMBINE_003, merged.map(lambda pair: pair[0]).validation_results == expected
    )
    bound = merged.bind(lambda pair: ValidatedResult.success(pair[0]))
    expect_that(AC_COMBINE_003, bound.validation_results == expected)
    seen: list[Sequence[ValidationError]] = []

    def recovery(errors: Sequence[ValidationError]) -> tuple[int, str]:
        seen.append(errors)
        return (0, "")

    merged.recover(recovery)
    merged.tap_error(seen.append)
    merged.value_or_else(recovery)
    expect_that(
        AC_COMBINE_003, len(seen) == 3 and all(errors == expected for errors in seen)
    )
