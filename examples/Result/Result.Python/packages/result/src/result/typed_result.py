from collections.abc import Awaitable, Callable
from dataclasses import dataclass, replace
from typing import Self, cast

from .i_result import IResult
lazy from .pending_typed_result import PendingTypedResult


@dataclass(frozen=True, slots=True)
class TypedResult[TResult, TError](IResult):
    """A success with a value, or a failure with one error of a type that the caller
    chooses.

    It never changes once made: every method returns a new result. Two results with
    the same state, value and error are equal, and hash alike, as C#'s records do.
    """

    _is_success: bool
    _value: TResult | None
    _error: TError | None

    @property
    def is_success(self) -> bool:
        return self._is_success

    @property
    def value(self) -> TResult | None:
        return self._value

    @property
    def error(self) -> TError | None:
        return self._error

    def with_is_success(self, is_success: bool) -> Self:
        return replace(self, _is_success=is_success)

    @property
    def is_failure(self) -> bool:
        return not self.is_success

    def with_value(self, value: TResult | None) -> Self:
        return replace(self, _value=value)

    def with_error(self, error: TError | None) -> Self:
        return replace(self, _error=error)

    def value_or_throw(self) -> TResult:
        """RESULT:OP-VALUE-OR-THROW-TYPED

        Raises:
            RuntimeError: On a failure, which has no value. The message shows the
                error. C# throws an InvalidOperationException.
        """
        if not self.is_success:
            raise RuntimeError(f"Cannot get value from a failed result: {self.error}")
        return cast(TResult, self.value)

    @staticmethod
    def success(value: TResult) -> TypedResult[TResult, TError]:
        """RESULT:OP-SUCCESS-TYPED"""
        return TypedResult(True, value, None)

    @staticmethod
    def failure(error: TError) -> TypedResult[TResult, TError]:
        """RESULT:OP-FAILURE-TYPED"""
        return TypedResult(False, None, error)

    def match_[TMatch](
        self,
        on_success: Callable[[TResult], TMatch],
        on_failure: Callable[[TError], TMatch],
    ) -> TMatch:
        """RESULT:OP-MATCH-TYPED"""
        if self.is_success:
            return on_success(cast(TResult, self.value))
        return on_failure(cast(TError, self.error))

    async def match_async[TMatch](
        self,
        on_success: Callable[[TResult], Awaitable[TMatch]],
        on_failure: Callable[[TError], Awaitable[TMatch]],
    ) -> TMatch:
        """RESULT:OP-MATCH-ASYNC-TYPED"""
        return await self.match_(on_success, on_failure)

    def map[TOut](self, mapper: Callable[[TResult], TOut]) -> TypedResult[TOut, TError]:
        """RESULT:OP-MAP-TYPED"""
        return self.bind(lambda value: TypedResult.success(mapper(value)))

    def bind[TOut](
        self, binder: Callable[[TResult], TypedResult[TOut, TError]]
    ) -> TypedResult[TOut, TError]:
        """RESULT:OP-BIND-TYPED"""
        if self.is_success:
            return binder(cast(TResult, self.value))
        return TypedResult.failure(cast(TError, self.error))

    def then[TOut](
        self, binder: Callable[[TResult], TypedResult[TOut, TError]]
    ) -> TypedResult[TOut, TError]:
        """RESULT:OP-THEN-TYPED"""
        return self.bind(binder)

    def map_async[TOut](
        self, mapper: Callable[[TResult], Awaitable[TOut]]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-MAP-ASYNC-TYPED"""

        async def mapped(value: TResult) -> TypedResult[TOut, TError]:
            return TypedResult.success(await mapper(value))

        return self.bind_async(mapped)

    def bind_async[TOut](
        self, binder: Callable[[TResult], Awaitable[TypedResult[TOut, TError]]]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-BIND-ASYNC-TYPED"""

        async def bound() -> TypedResult[TOut, TError]:
            if self.is_success:
                return await binder(cast(TResult, self.value))
            return TypedResult.failure(cast(TError, self.error))

        return PendingTypedResult(bound())

    def then_async[TOut](
        self, binder: Callable[[TResult], Awaitable[TypedResult[TOut, TError]]]
    ) -> PendingTypedResult[TOut, TError]:
        """RESULT:OP-THEN-ASYNC-TYPED"""
        return self.bind_async(binder)

    def recover(
        self, recovery: Callable[[TError], TResult]
    ) -> TypedResult[TResult, TError]:
        """RESULT:OP-RECOVER-TYPED"""
        if self.is_success:
            return self
        return TypedResult.success(recovery(cast(TError, self.error)))

    def recover_async(
        self, recovery: Callable[[TError], Awaitable[TResult]]
    ) -> PendingTypedResult[TResult, TError]:
        """RESULT:OP-RECOVER-ASYNC-TYPED"""

        async def recovered() -> TypedResult[TResult, TError]:
            if self.is_success:
                return self
            return TypedResult.success(await recovery(cast(TError, self.error)))

        return PendingTypedResult(recovered())

    def tap(self, action: Callable[[TResult], None]) -> TypedResult[TResult, TError]:
        """RESULT:OP-TAP-TYPED"""
        if self.is_success:
            action(cast(TResult, self.value))
        return self

    def tap_async(
        self, action: Callable[[TResult], Awaitable[None]]
    ) -> PendingTypedResult[TResult, TError]:
        """RESULT:OP-TAP-ASYNC-TYPED"""

        async def tapped() -> TypedResult[TResult, TError]:
            if self.is_success:
                await action(cast(TResult, self.value))
            return self

        return PendingTypedResult(tapped())

    def tap_error(
        self, action: Callable[[TError], None]
    ) -> TypedResult[TResult, TError]:
        """RESULT:OP-TAP-ERROR-TYPED"""
        if not self.is_success:
            action(cast(TError, self.error))
        return self

    def tap_error_async(
        self, action: Callable[[TError], Awaitable[None]]
    ) -> PendingTypedResult[TResult, TError]:
        """RESULT:OP-TAP-ERROR-ASYNC-TYPED"""

        async def tapped() -> TypedResult[TResult, TError]:
            if not self.is_success:
                await action(cast(TError, self.error))
            return self

        return PendingTypedResult(tapped())

    def value_or_default(self, fallback: TResult) -> TResult:
        """RESULT:OP-VALUE-OR-DEFAULT-TYPED"""
        return cast(TResult, self.value) if self.is_success else fallback

    def value_or_else(self, fallback: Callable[[TError], TResult]) -> TResult:
        """RESULT:OP-VALUE-OR-ELSE-TYPED"""
        return self.match_(lambda value: value, fallback)
