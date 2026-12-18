import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_009
from samples import StrictAccountBuilder, expect_that
from targets import InvalidOperation


@pytest.mark.rac(AC_GEN_009.id)
def test_ac_gen_009() -> None:
    asyncio.run(_check())


async def _check() -> None:
    failed = await StrictAccountBuilder().build_result_async(asyncio.Event())
    expect_that(
        AC_GEN_009,
        failed.is_failure
        and isinstance(failed.error, InvalidOperation)
        and str(failed.error) == "Owner is required.",
    )
    built = (
        await StrictAccountBuilder()
        .with_owner("Ada")
        .build_result_async(asyncio.Event())
    )
    expect_that(AC_GEN_009, built.is_success and built.value_or_throw().owner == "Ada")
