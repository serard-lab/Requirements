from concurrent.futures import ThreadPoolExecutor
from threading import Barrier

import pytest
from builder import Reference
from builder_requirements.ids_g import AC_REF_004
from samples import expect_that, thrown


@pytest.mark.rac(AC_REF_004.id)
def test_ac_ref_004() -> None:
    # Threads resolve the reference at once: a barrier starts the 32 of each round together.
    def attempt(reference: Reference[str], start: Barrier, index: int) -> str | None:
        start.wait()
        value = f"value-{index}"
        return value if thrown(reference.resolve, value) is None else None

    with ThreadPoolExecutor(32) as pool:
        for _ in range(20):
            reference = Reference[str]()
            start = Barrier(32)
            outcomes = list(
                pool.map(attempt, [reference] * 32, [start] * 32, range(32))
            )
            winners = [outcome for outcome in outcomes if outcome is not None]
            expect_that(
                AC_REF_004, len(winners) == 1 and reference.resolved() == winners[0]
            )
