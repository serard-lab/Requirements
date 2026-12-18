import asyncio

import pytest
from builder_requirements.ids_g import AC_TYPED_002
from result import TypedResult
from samples import TypedProbeBuilder, expect_that


@pytest.mark.rac(AC_TYPED_002.id)
def test_ac_typed_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builder = TypedProbeBuilder()
    built = await builder.build_result_async(asyncio.Event())
    expect_that(
        AC_TYPED_002,
        built == TypedResult.success("typed") and builder.instantiations == 1,
    )
