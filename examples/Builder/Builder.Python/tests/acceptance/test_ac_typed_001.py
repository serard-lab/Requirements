import asyncio

import pytest
from builder_requirements.ids_g import AC_TYPED_001
from samples import TypedProbeBuilder, expect_that
from targets import InvalidOperation


@pytest.mark.rac(AC_TYPED_001.id)
def test_ac_typed_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builder = TypedProbeBuilder("invalid", "still invalid")
    built = await builder.build_result_async(asyncio.Event())
    expect_that(
        AC_TYPED_001,
        built.is_failure
        and isinstance(built.error, InvalidOperation)
        and str(built.error) == "invalid; still invalid"
        and builder.instantiations == 0,
    )
