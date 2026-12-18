import asyncio

import pytest
from builder import Reference
from builder_requirements.ids_g import AC_BUILD_005
from result import ValidatedResult
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_BUILD_005.id)
def test_ac_build_005() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def instantiate(*_: object) -> ValidatedResult[Reference[str]]:
        return ValidatedResult.success(Reference[str].unresolved())

    builder = ProbeBuilder()
    builder.on_instantiate = instantiate
    built = await builder.build_async()
    error = built.validation_result
    expect_that(
        AC_BUILD_005,
        built.is_failure
        and error is not None
        and error.error_message
        == "Instantiate must return the provided reference or a resolved reference.",
    )
    expect_that(AC_BUILD_005, not builder.reference().is_resolved)
