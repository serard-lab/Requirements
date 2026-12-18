import asyncio
from collections.abc import Awaitable, Callable, Generator
from typing import Self

lazy from .typed_result import TypedResult


class PendingTypedResult[TResult, TError](Awaitable[TypedResult[TResult, TError]]):
    """A typed result that is still being computed, as C#'s Task<Result<T, TError>>.

    Its methods chain steps without awaiting each one, and await gives the
    result. It never changes: every method returns a new pending result. The
    first await runs the computation as an asyncio task, so that it runs once
    however many times the pending result is awaited, as a Task does.
    """

    __slots__ = ("_source", "_task")

    def __init__(self, value: Awaitable[TypedResult[TResult, TError]]) -> None:
        self._source = value
        self._task: asyncio.Future[TypedResult[TResult, TError]] | None = None

    def map_async[TOut](
        self, mapper: Callable[[TResult], TOut]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-MAP-TASK-TYPED"""
        return PendingTypedResult(self._step(lambda result: result.map(mapper)))

    def map_await_async[TOut](
        self, mapper: Callable[[TResult], Awaitable[TOut]]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-MAP-TASK-ASYNC-TYPED"""
        return PendingTypedResult(
            self._await_step(lambda result: result.map_async(mapper))
        )

    def bind_async[TOut](
        self, binder: Callable[[TResult], TypedResult[TOut, TError]]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-BIND-TASK-TYPED"""
        return PendingTypedResult(self._step(lambda result: result.bind(binder)))

    def bind_await_async[TOut](
        self, binder: Callable[[TResult], Awaitable[TypedResult[TOut, TError]]]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-BIND-TASK-ASYNC-TYPED"""
        return PendingTypedResult(
            self._await_step(lambda result: result.bind_async(binder))
        )

    def then_async[TOut](
        self, binder: Callable[[TResult], TypedResult[TOut, TError]]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-THEN-TASK-TYPED"""
        return self.bind_async(binder)

    def recover_async(self, recovery: Callable[[TError], TResult]) -> Self:
        """RESULT:OP-RECOVER-TASK-TYPED"""
        return type(self)(self._step(lambda result: result.recover(recovery)))

    def tap_async(self, action: Callable[[TResult], None]) -> Self:
        """RESULT:OP-TAP-TASK-TYPED"""
        return type(self)(self._step(lambda result: result.tap(action)))

    def tap_error_async(self, action: Callable[[TError], None]) -> Self:
        """RESULT:OP-TAP-ERROR-TASK-TYPED"""
        return type(self)(self._step(lambda result: result.tap_error(action)))

    async def match_async[TMatch](
        self,
        on_success: Callable[[TResult], TMatch],
        on_failure: Callable[[TError], TMatch],
    ) -> TMatch:
        """RESULT:OP-MATCH-TASK-TYPED"""
        return (await self).match_(on_success, on_failure)

    def __await__(self) -> Generator[object, None, TypedResult[TResult, TError]]:
        return self._result().__await__()

    async def _result(self) -> TypedResult[TResult, TError]:
        if self._task is None:
            self._task = asyncio.ensure_future(self._source)
        return await self._task

    async def _step[TOut](
        self,
        step: Callable[[TypedResult[TResult, TError]], TypedResult[TOut, TError]],
    ) -> TypedResult[TOut, TError]:
        """A step that runs on the awaited result."""
        return step(await self)

    async def _await_step[TOut](
        self,
        step: Callable[
            [TypedResult[TResult, TError]], Awaitable[TypedResult[TOut, TError]]
        ],
    ) -> TypedResult[TOut, TError]:
        """A step that runs on the awaited result, and that is awaited in turn."""
        return await step(await self)
