import asyncio

import pytest
from builder import VisitedObjects
from builder_requirements.ids_g import AC_BUILD_003
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_BUILD_003.id)
def test_ac_build_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builder = ProbeBuilder()
    reference = builder.reference()
    expect_that(AC_BUILD_003, not reference.is_resolved)
    first = await builder.build_async()
    second = await builder.build_async(VisitedObjects())
    expect_that(
        AC_BUILD_003,
        first.value_or_throw() is reference and second.value_or_throw() is reference,
    )
    expect_that(AC_BUILD_003, builder.validations == 1 and builder.instantiations == 1)
