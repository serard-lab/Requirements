from concurrent.futures import ThreadPoolExecutor

import pytest
from result import ValidatedResult, ValidationError
from result_requirements.ids_g import AC_STATE_006
from samples import expect_that


@pytest.mark.rac(AC_STATE_006.id)
def test_ac_state_006() -> None:
    # Readers on several threads share one success and one failure.
    success = ValidatedResult.success("hello")
    failure: ValidatedResult[str] = ValidatedResult.failure(
        ValidationError("err", ["Field"])
    )

    def read(_: int) -> tuple[object, ...]:
        return (
            success.value_or_throw(),
            len(failure.validation_results),
            success.match_(lambda _: 1, lambda _: 2),
        )

    with ThreadPoolExecutor(max_workers=8) as pool:
        reads = list(pool.map(read, range(500)))
    expect_that(AC_STATE_006, all(read == ("hello", 1, 1) for read in reads))
