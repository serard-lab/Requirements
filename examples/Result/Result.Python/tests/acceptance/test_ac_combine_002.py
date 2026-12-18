from collections.abc import Callable
from typing import Any

import pytest
from result import Result, ValidatedResult
from result_requirements.ids_g import AC_COMBINE_002
from samples import error, expect_that, failed


@pytest.mark.rac(AC_COMBINE_002.id)
def test_ac_combine_002() -> None:
    # Every pattern of failures for each arity: the errors are those of the failed inputs, in the order of the inputs.
    combiners: dict[int, Callable[..., ValidatedResult[Any]]] = {
        2: Result.combine2,
        3: Result.combine3,
        4: Result.combine4,
        5: Result.combine5,
        6: Result.combine6,
        7: Result.combine7,
    }
    for arity, combine in combiners.items():
        for pattern in range(1, 1 << arity):
            inputs: list[ValidatedResult[int]] = [
                ValidatedResult.failure(error(index + 1))
                if pattern & (1 << index)
                else ValidatedResult.success(index)
                for index in range(arity)
            ]
            expected = tuple(
                item for result in inputs for item in result.validation_results
            )
            expect_that(AC_COMBINE_002, combine(*inputs).validation_results == expected)
    first = Result.combine2(failed(1), failed(2))
    expect_that(
        AC_COMBINE_002, first.is_failure and first.validation_result == error(1)
    )
