import asyncio

import pytest
from result_requirements.ids_g import AC_TAP_003
from samples import (
    Kind,
    Seen,
    every_kind,
    expect_that,
    failed,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_TAP_003.id)
def test_ac_tap_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def check(t: Kind) -> None:
        for validated in (ok(sample(t)), failed()):
            now, later = Seen(), Seen()
            expected = validated.tap(now.add).tap_error(now.count)
            actual = await (await validated.tap_async(later.add_async)).tap_error_async(
                later.count_async
            )
            expect_that(AC_TAP_003, actual == expected and now.items == later.items)
        for typed in (typed_ok(sample(t)), typed_failed("e")):
            now, later = Seen(), Seen()
            expected_typed = typed.tap(now.add).tap_error(now.add)
            actual_typed = await (
                await typed.tap_async(later.add_async)
            ).tap_error_async(later.add_async)
            expect_that(
                AC_TAP_003, actual_typed == expected_typed and now.items == later.items
            )

    for (t,) in every_kind(1):
        await check(t)
