import asyncio

import pytest
from builder_requirements.ids_g import AC_BUILD_002
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_BUILD_002.id)
def test_ac_build_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    # asyncio runs the builds on one thread: the 20 builds are tasks, which interleave while the first one waits.
    builder = ProbeBuilder()
    builds = await asyncio.gather(
        *[builder.build_async(None, asyncio.Event()) for _ in range(20)]
    )
    expect_that(AC_BUILD_002, all(built.is_success for built in builds))
    first = builds[0].value_or_throw()
    expect_that(AC_BUILD_002, all(built.value_or_throw() is first for built in builds))
    expect_that(
        AC_BUILD_002, builder.instantiations == 1 and first.resolved() == "made"
    )
