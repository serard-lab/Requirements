import asyncio
from collections.abc import Awaitable, Callable, Generator, Sequence
from typing import Self

from .validation_error import ValidationError
lazy from .validated_result import ValidatedResult


class PendingValidatedResult[TResult](Awaitable[ValidatedResult[TResult]]):
    """A validated result that is still being computed, as C#'s Task<Result<T>>.

    Its methods chain steps without awaiting each one, and await gives the
    result. It never changes: every method returns a new pending result. The
    first await runs the computation as an asyncio task, so that it runs once
    however many times the pending result is awaited, as a Task does.
    """

    __slots__ = ("_source", "_task")

    def __init__(self, value: Awaitable[ValidatedResult[TResult]]) -> None:
        self._source = value
        self._task: asyncio.Future[ValidatedResult[TResult]] | None = None

    def map_async[TOut](
        self, mapper: Callable[[TResult], TOut]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-MAP-TASK"""
        return PendingValidatedResult(self._step(lambda result: result.map(mapper)))

    def map_await_async[TOut](
        self, mapper: Callable[[TResult], Awaitable[TOut]]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-MAP-TASK-ASYNC"""
        return PendingValidatedResult(
            self._await_step(lambda result: result.map_async(mapper))
        )

    def bind_async[TOut](
        self, binder: Callable[[TResult], ValidatedResult[TOut]]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-BIND-TASK"""
        return PendingValidatedResult(self._step(lambda result: result.bind(binder)))

    def bind_await_async[TOut](
        self, binder: Callable[[TResult], Awaitable[ValidatedResult[TOut]]]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-BIND-TASK-ASYNC"""
        return PendingValidatedResult(
            self._await_step(lambda result: result.bind_async(binder))
        )

    def then_async[TOut](
        self, binder: Callable[[TResult], ValidatedResult[TOut]]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-THEN-TASK"""
        return self.bind_async(binder)

    def recover_async(
        self, recovery: Callable[[Sequence[ValidationError]], TResult]
    ) -> Self:
        """RESULT:OP-RECOVER-TASK"""
        return type(self)(self._step(lambda result: result.recover(recovery)))

    def tap_async(self, action: Callable[[TResult], None]) -> Self:
        """RESULT:OP-TAP-TASK"""
        return type(self)(self._step(lambda result: result.tap(action)))

    def tap_error_async(
        self, action: Callable[[Sequence[ValidationError]], None]
    ) -> Self:
        """RESULT:OP-TAP-ERROR-TASK"""
        return type(self)(self._step(lambda result: result.tap_error(action)))

    async def match_async[TMatch](
        self,
        on_success: Callable[[TResult], TMatch],
        on_failure: Callable[[Sequence[ValidationError]], TMatch],
    ) -> TMatch:
        """RESULT:OP-MATCH-TASK"""
        return (await self).match_(on_success, on_failure)

    def __await__(self) -> Generator[object, None, ValidatedResult[TResult]]:
        return self._result().__await__()

    async def _result(self) -> ValidatedResult[TResult]:
        if self._task is None:
            self._task = asyncio.ensure_future(self._source)
        return await self._task

    async def _step[TOut](
        self, step: Callable[[ValidatedResult[TResult]], ValidatedResult[TOut]]
    ) -> ValidatedResult[TOut]:
        """A step that runs on the awaited result."""
        return step(await self)

    async def _await_step[TOut](
        self,
        step: Callable[[ValidatedResult[TResult]], Awaitable[ValidatedResult[TOut]]],
    ) -> ValidatedResult[TOut]:
        """A step that runs on the awaited result, and that is awaited in turn."""
        return await step(await self)
