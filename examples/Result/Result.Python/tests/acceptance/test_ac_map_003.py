import asyncio

import pytest
from result_requirements.ids_g import AC_MAP_003
from samples import (
    Kind,
    Sample,
    every_kind,
    expect_that,
    failed,
    length,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_MAP_003.id)
def test_ac_map_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def check(t: Kind, u: Kind) -> None:
        def mapper(value: Sample) -> Sample:
            return sample(u, length(value))

        async def mapper_async(value: Sample) -> Sample:
            return mapper(value)

        for validated in (ok(sample(t)), failed()):
            expect_that(
                AC_MAP_003,
                await validated.map_async(mapper_async) == validated.map(mapper),
            )
        for typed in (typed_ok(sample(t)), typed_failed("e")):
            expect_that(
                AC_MAP_003, await typed.map_async(mapper_async) == typed.map(mapper)
            )

    for t, u in every_kind(2):
        await check(t, u)
