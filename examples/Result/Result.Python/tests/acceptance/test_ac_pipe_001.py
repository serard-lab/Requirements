import asyncio
from collections.abc import Sequence

import pytest
from result import ValidatedResult, ValidationError
from result_requirements.ids_g import AC_PIPE_001
from samples import (
    Kind,
    Sample,
    Seen,
    error,
    every_kind,
    expect_that,
    failed,
    length,
    ok,
    pending_validated,
    sample,
)


@pytest.mark.rac(AC_PIPE_001.id)
def test_ac_pipe_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def check(t: Kind) -> None:
        def mapper(value: Sample) -> int:
            return length(value)

        async def mapper_async(value: Sample) -> int:
            return mapper(value)

        def binder(value: Sample) -> ValidatedResult[int]:
            if length(value) > 2:
                return ValidatedResult.success(1)
            return ValidatedResult.failure(error(3))

        async def binder_async(value: Sample) -> ValidatedResult[int]:
            return binder(value)

        def recovery(errors: Sequence[ValidationError]) -> Sample:
            return sample(t, len(errors) + 10)

        def describe(value: Sample) -> str:
            return f"ok {value}"

        def describe_errors(errors: Sequence[ValidationError]) -> str:
            return f"failed {len(errors)}"

        for validated in (ok(sample(t, 1)), ok(sample(t, 1000)), failed()):
            pending = pending_validated
            expect_that(
                AC_PIPE_001,
                await pending(validated).map_async(mapper) == validated.map(mapper),
            )
            mapped = await pending(validated).map_await_async(mapper_async)
            expect_that(AC_PIPE_001, mapped == validated.map(mapper))
            expect_that(
                AC_PIPE_001,
                await pending(validated).bind_async(binder) == validated.bind(binder),
            )
            bound = await pending(validated).bind_await_async(binder_async)
            expect_that(AC_PIPE_001, bound == validated.bind(binder))
            expect_that(
                AC_PIPE_001,
                await pending(validated).then_async(binder) == validated.bind(binder),
            )
            recovered = await pending(validated).recover_async(recovery)
            expect_that(AC_PIPE_001, recovered == validated.recover(recovery))
            now, later = Seen(), Seen()
            expected = validated.tap(now.add).tap_error(now.count)
            actual = (
                await pending(validated)
                .tap_async(later.add)
                .tap_error_async(later.count)
            )
            expect_that(AC_PIPE_001, actual == expected and now.items == later.items)
            described = await pending(validated).match_async(describe, describe_errors)
            expect_that(
                AC_PIPE_001, described == validated.match_(describe, describe_errors)
            )

    for (t,) in every_kind(1):
        await check(t)
