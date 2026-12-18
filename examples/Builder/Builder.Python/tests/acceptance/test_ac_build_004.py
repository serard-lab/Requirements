import asyncio

import pytest
from builder import Reference
from builder_requirements.ids_g import AC_BUILD_004
from result import ValidatedResult
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_BUILD_004.id)
def test_ac_build_004() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def instantiate(*_: object) -> ValidatedResult[Reference[str]]:
        return ValidatedResult.success(Reference.resolved_to("from another reference"))

    builder = ProbeBuilder()
    builder.on_instantiate = instantiate
    built = await builder.build_async()
    expect_that(
        AC_BUILD_004, built.is_success and built.value_or_throw() is builder.reference()
    )
    expect_that(
        AC_BUILD_004, builder.reference().resolved() == "from another reference"
    )
