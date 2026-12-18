import asyncio

import pytest
from builder_requirements.ids_g import AC_BUILD_001
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_BUILD_001.id)
def test_ac_build_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builder = ProbeBuilder()
    built = await builder.build_async()
    reference = built.value_or_throw()
    expect_that(
        AC_BUILD_001,
        built.is_success and reference.is_resolved and reference.resolved() == "made",
    )
    expect_that(AC_BUILD_001, builder.calls == ["validate", "instantiate"])
