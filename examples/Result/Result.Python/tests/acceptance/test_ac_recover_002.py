import asyncio
from collections.abc import Sequence

import pytest
from result import ValidationError
from result_requirements.ids_g import AC_RECOVER_002
from samples import (
    Kind,
    Sample,
    every_kind,
    expect_that,
    failed,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_RECOVER_002.id)
def test_ac_recover_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def check(t: Kind) -> None:
        def recovery(errors: Sequence[ValidationError]) -> Sample:
            return sample(t, len(errors) + 10)

        async def recovery_async(errors: Sequence[ValidationError]) -> Sample:
            return recovery(errors)

        def typed_recovery(failure: str) -> Sample:
            return sample(t, len(failure) + 10)

        async def typed_recovery_async(failure: str) -> Sample:
            return typed_recovery(failure)

        for validated in (ok(sample(t)), failed()):
            expect_that(
                AC_RECOVER_002,
                await validated.recover_async(recovery_async)
                == validated.recover(recovery),
            )
        for typed in (typed_ok(sample(t)), typed_failed("e")):
            expect_that(
                AC_RECOVER_002,
                await typed.recover_async(typed_recovery_async)
                == typed.recover(typed_recovery),
            )

    for (t,) in every_kind(1):
        await check(t)
