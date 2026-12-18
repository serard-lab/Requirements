import asyncio

import pytest
from result import Result, TypedResult
from result_requirements.ids_g import AC_TRY_004
from samples import (
    ArgumentError,
    InvalidOperationError,
    Kind,
    Sample,
    every_kind,
    expect_that,
    later,
    rejected,
    sample,
)


@pytest.mark.rac(AC_TRY_004.id)
def test_ac_try_004() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def check(t: Kind) -> None:
        value = sample(t)
        success = await Result.from_try_async(
            InvalidOperationError, lambda: later(value)
        )
        expect_that(AC_TRY_004, success == TypedResult.success(value))
        raised = InvalidOperationError("boom")

        async def fail() -> Sample:
            raise raised

        failure = await Result.from_try_async(InvalidOperationError, fail)
        expect_that(AC_TRY_004, failure.error is raised)
        other = ArgumentError("unexpected")

        async def fail_otherwise() -> Sample:
            await asyncio.sleep(0)
            raise other

        caught = await rejected(
            lambda: Result.from_try_async(InvalidOperationError, fail_otherwise)
        )
        expect_that(AC_TRY_004, caught is other)

    for (t,) in every_kind(1):
        await check(t)
