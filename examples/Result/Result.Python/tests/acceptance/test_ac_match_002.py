import asyncio
from collections.abc import Sequence

import pytest
from result import Result, ValidationError
from result_requirements.ids_g import AC_MATCH_002
from samples import (
    Kind,
    Sample,
    error,
    every_kind,
    expect_that,
    failed,
    later,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_MATCH_002.id)
def test_ac_match_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    success = await Result.success().match_async(
        lambda: later("success"), lambda: later("failure")
    )
    expect_that(AC_MATCH_002, success == "success")
    failure = await Result.failure().match_async(
        lambda: later("success"), lambda: later("failure")
    )
    expect_that(AC_MATCH_002, failure == "failure")

    async def describe(value: Sample) -> object:
        return value

    async def errors_of(errors: Sequence[ValidationError]) -> object:
        return errors

    async def failed_text(_: object) -> object:
        return "failure"

    async def check(t: Kind, e: Kind) -> None:
        value = sample(t)
        expect_that(
            AC_MATCH_002, await ok(value).match_async(describe, failed_text) == value
        )
        expect_that(
            AC_MATCH_002,
            await failed().match_async(failed_text, errors_of) == (error(),),
        )
        expect_that(
            AC_MATCH_002,
            await typed_ok(value).match_async(describe, failed_text) == value,
        )
        typed_error = sample(e)
        expect_that(
            AC_MATCH_002,
            await typed_failed(typed_error).match_async(failed_text, describe)
            == typed_error,
        )

    for t, e in every_kind(2):
        await check(t, e)
