from concurrent.futures import ThreadPoolExecutor
from threading import Barrier

import pytest
from builder import MemberName, ValidationResult
from builder_requirements.ids_g import AC_ERRORS_005
from samples import Item, expect_that, members, messages, same


@pytest.mark.rac(AC_ERRORS_005.id)
def test_ac_errors_005() -> None:
    # Threads add the 400 errors at once: a barrier starts the 8 members together.
    validation = ValidationResult()

    def add(member: int, start: Barrier) -> None:
        start.wait()
        for error in range(50):
            validation.add_error(
                MemberName(f"m{member}", Item), Exception(f"{member}-{error}")
            )

    start = Barrier(8)
    with ThreadPoolExecutor(8) as pool:
        list(pool.map(add, range(8), [start] * 8))
    merged = validation.to_validation_error()
    expected = [f"{member}-{error}" for member in range(8) for error in range(50)]
    expect_that(AC_ERRORS_005, same(messages(merged), *expected))
    expect_that(
        AC_ERRORS_005,
        same(members(merged), *[f"Item.m{member}" for member in range(8)]),
    )
