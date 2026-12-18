import asyncio

import pytest
from result import TypedResult
from result_requirements.ids_g import AC_PIPE_002
from samples import (
    Kind,
    Sample,
    Seen,
    every_kind,
    expect_that,
    length,
    pending_typed,
    sample,
    typed_failed,
    typed_ok,
)


@pytest.mark.rac(AC_PIPE_002.id)
def test_ac_pipe_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def check(t: Kind) -> None:
        def mapper(value: Sample) -> int:
            return length(value)

        async def mapper_async(value: Sample) -> int:
            return mapper(value)

        def binder(value: Sample) -> TypedResult[int, str]:
            if length(value) > 2:
                return TypedResult.success(1)
            return TypedResult.failure("short")

        async def binder_async(value: Sample) -> TypedResult[int, str]:
            return binder(value)

        def recovery(failure: str) -> Sample:
            return sample(t, len(failure) + 10)

        def describe(value: Sample) -> str:
            return f"ok {value}"

        def describe_error(failure: str) -> str:
            return f"failed {failure}"

        for typed in (
            typed_ok(sample(t, 1)),
            typed_ok(sample(t, 1000)),
            typed_failed("e"),
        ):
            pending = pending_typed
            expect_that(
                AC_PIPE_002, await pending(typed).map_async(mapper) == typed.map(mapper)
            )
            mapped = await pending(typed).map_await_async(mapper_async)
            expect_that(AC_PIPE_002, mapped == typed.map(mapper))
            expect_that(
                AC_PIPE_002,
                await pending(typed).bind_async(binder) == typed.bind(binder),
            )
            bound = await pending(typed).bind_await_async(binder_async)
            expect_that(AC_PIPE_002, bound == typed.bind(binder))
            expect_that(
                AC_PIPE_002,
                await pending(typed).then_async(binder) == typed.bind(binder),
            )
            recovered = await pending(typed).recover_async(recovery)
            expect_that(AC_PIPE_002, recovered == typed.recover(recovery))
            now, later = Seen(), Seen()
            expected = typed.tap(now.add).tap_error(now.add)
            actual = (
                await pending(typed).tap_async(later.add).tap_error_async(later.add)
            )
            expect_that(AC_PIPE_002, actual == expected and now.items == later.items)
            described = await pending(typed).match_async(describe, describe_error)
            expect_that(
                AC_PIPE_002, described == typed.match_(describe, describe_error)
            )

    for (t,) in every_kind(1):
        await check(t)
