import asyncio

import pytest
from builder import Reference
from builder_requirements.ids_g import AC_BUILD_006
from result import ValidatedResult, ValidationError
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_BUILD_006.id)
def test_ac_build_006() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def instantiate(*_: object) -> ValidatedResult[Reference[str]]:
        return ValidatedResult.failure(ValidationError("instantiate failed", ["Name"]))

    builder = ProbeBuilder()
    builder.on_instantiate = instantiate
    built = await builder.build_async()
    error = built.validation_result
    expect_that(
        AC_BUILD_006,
        built.is_failure
        and error is not None
        and error.error_message == "instantiate failed"
        and error.member_names == ("Name",),
    )
    expect_that(AC_BUILD_006, not builder.reference().is_resolved)
