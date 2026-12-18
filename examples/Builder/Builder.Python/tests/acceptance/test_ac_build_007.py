import asyncio

import pytest
from builder_requirements.ids_g import AC_BUILD_007
from samples import ProbeBuilder, expect_that, rejected


@pytest.mark.rac(AC_BUILD_007.id)
def test_ac_build_007() -> None:
    asyncio.run(_check())


async def _check() -> None:
    # C#'s cancelled token is a set asyncio.Event, and its OperationCanceledException is asyncio.CancelledError.
    cancelled = asyncio.Event()
    cancelled.set()
    builder = ProbeBuilder()
    caught = await rejected(lambda: builder.build_async(None, cancelled))
    expect_that(AC_BUILD_007, isinstance(caught, asyncio.CancelledError))
    expect_that(AC_BUILD_007, builder.calls == [])
    # A built builder has nothing left to do: it returns its reference.
    await builder.build_async()
    again = await builder.build_async(None, cancelled)
    expect_that(
        AC_BUILD_007, again.is_success and again.value_or_throw() is builder.reference()
    )
