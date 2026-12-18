import asyncio

import pytest
from result import TypedResult, ValidatedResult
from result_requirements.ids_g import AC_BIND_003
from samples import (
    Kind,
    Sample,
    error,
    every_kind,
    expect_that,
    failed,
    length,
    ok,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_BIND_003.id)
def test_ac_bind_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def check(t: Kind) -> None:
        def binder(value: Sample) -> ValidatedResult[int]:
            if length(value) > 2:
                return ValidatedResult.success(length(value))
            return ValidatedResult.failure(error(3))

        async def binder_async(value: Sample) -> ValidatedResult[int]:
            return binder(value)

        def typed_binder(value: Sample) -> TypedResult[int, str]:
            if length(value) > 2:
                return TypedResult.success(length(value))
            return TypedResult.failure("short")

        async def typed_binder_async(value: Sample) -> TypedResult[int, str]:
            return typed_binder(value)

        for validated in (ok(sample(t, 1)), ok(sample(t, 1000)), failed()):
            expect_that(AC_BIND_003, validated.then(binder) == validated.bind(binder))
            expect_that(
                AC_BIND_003,
                await validated.then_async(binder_async) == validated.bind(binder),
            )
        for typed in (
            typed_ok(sample(t, 1)),
            typed_ok(sample(t, 1000)),
            typed_failed("e"),
        ):
            expect_that(
                AC_BIND_003, typed.then(typed_binder) == typed.bind(typed_binder)
            )
            expect_that(
                AC_BIND_003,
                await typed.then_async(typed_binder_async) == typed.bind(typed_binder),
            )

    for (t,) in every_kind(1):
        await check(t)
