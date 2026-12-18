import asyncio

import pytest
from builder_requirements.ids_g import AC_VALID_001
from samples import ProbeBuilder, expect_that, members, messages


@pytest.mark.rac(AC_VALID_001.id)
def test_ac_valid_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builder = ProbeBuilder()
    builder.on_validate = lambda: ProbeBuilder.invalid("too short", "not a word")
    built = await builder.build_async()
    expect_that(
        AC_VALID_001,
        built.is_failure
        and builder.instantiations == 0
        and not builder.reference().is_resolved,
    )
    # The messages of one member keep their order. A member is named by its class.
    expect_that(
        AC_VALID_001, messages(built.validation_result) == ["too short", "not a word"]
    )
    expect_that(
        AC_VALID_001,
        members(built.validation_result) == [f"{ProbeBuilder.__name__}.name"],
    )
