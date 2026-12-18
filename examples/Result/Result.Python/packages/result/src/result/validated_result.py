from collections.abc import Awaitable, Callable, Sequence
from dataclasses import dataclass, replace
from typing import Self, cast

from .i_result import IResult
from .validation_error import ValidationError
lazy from .pending_validated_result import PendingValidatedResult


@dataclass(frozen=True, slots=True)
class ValidatedResult[TResult](IResult):
    """A success with a value, or a failure with the errors that explain it.

    It never changes once made: every method returns a new result. Two results
    with the same state, value and errors are equal, as C#'s records compare.
    """

    _is_success: bool
    _value: TResult | None
    _validation_results: tuple[ValidationError, ...]

    @property
    def is_success(self) -> bool:
        return self._is_success

    @property
    def value(self) -> TResult | None:
        return self._value

    @property
    def validation_results(self) -> tuple[ValidationError, ...]:
        return self._validation_results

    def with_is_success(self, is_success: bool) -> Self:
        return replace(self, _is_success=is_success)

    @property
    def is_failure(self) -> bool:
        return not self.is_success

    def with_value(self, value: TResult | None) -> Self:
        return replace(self, _value=value)

    def with_validation_results(
        self, validation_results: Sequence[ValidationError]
    ) -> Self:
        return replace(self, _validation_results=tuple(validation_results))

    @property
    def validation_result(self) -> ValidationError | None:
        """The first error, if any."""
        return self.validation_results[0] if self.validation_results else None

    def value_or_throw(self) -> TResult:
        """RESULT:OP-VALUE-OR-THROW

        Raises:
            RuntimeError: On a failure, which has no value. C# throws an
                InvalidOperationException.
        """
        if not self.is_success:
            raise RuntimeError("Cannot get value from a failed result.")
        return cast(TResult, self.value)

    @staticmethod
    def success(value: TResult) -> ValidatedResult[TResult]:
        """RESULT:OP-SUCCESS-VALIDATED"""
        return ValidatedResult(True, value, ())

    @staticmethod
    def failure(validation_result: ValidationError) -> ValidatedResult[TResult]:
        """RESULT:OP-FAILURE-VALIDATED"""
        return ValidatedResult(False, None, (validation_result,))

    def match_[TMatch](
        self,
        on_success: Callable[[TResult], TMatch],
        on_failure: Callable[[Sequence[ValidationError]], TMatch],
    ) -> TMatch:
        """RESULT:OP-MATCH"""
        if self.is_success:
            return on_success(cast(TResult, self.value))
        return on_failure(self.validation_results)

    async def match_async[TMatch](
        self,
        on_success: Callable[[TResult], Awaitable[TMatch]],
        on_failure: Callable[[Sequence[ValidationError]], Awaitable[TMatch]],
    ) -> TMatch:
        """RESULT:OP-MATCH-ASYNC"""
        return await self.match_(on_success, on_failure)

    def map[TOut](self, mapper: Callable[[TResult], TOut]) -> ValidatedResult[TOut]:
        """RESULT:OP-MAP"""
        return self.bind(lambda value: ValidatedResult.success(mapper(value)))

    def bind[TOut](
        self, binder: Callable[[TResult], ValidatedResult[TOut]]
    ) -> ValidatedResult[TOut]:
        """RESULT:OP-BIND"""
        if self.is_success:
            return binder(cast(TResult, self.value))
        return self._pass_on()

    def then[TOut](
        self, binder: Callable[[TResult], ValidatedResult[TOut]]
    ) -> ValidatedResult[TOut]:
        """RESULT:OP-THEN"""
        return self.bind(binder)

    def map_async[TOut](
        self, mapper: Callable[[TResult], Awaitable[TOut]]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-MAP-ASYNC"""

        async def mapped(value: TResult) -> ValidatedResult[TOut]:
            return ValidatedResult.success(await mapper(value))

        return self.bind_async(mapped)

    def bind_async[TOut](
        self, binder: Callable[[TResult], Awaitable[ValidatedResult[TOut]]]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-BIND-ASYNC"""

        async def bound() -> ValidatedResult[TOut]:
            if self.is_success:
                return await binder(cast(TResult, self.value))
            return self._pass_on()

        return PendingValidatedResult(bound())

    def then_async[TOut](
        self, binder: Callable[[TResult], Awaitable[ValidatedResult[TOut]]]
    ) -> PendingValidatedResult[TOut]:
        """RESULT:OP-THEN-ASYNC"""
        return self.bind_async(binder)

    def recover(
        self, recovery: Callable[[Sequence[ValidationError]], TResult]
    ) -> ValidatedResult[TResult]:
        """RESULT:OP-RECOVER"""
        if self._recoverable:
            return ValidatedResult.success(recovery(self.validation_results))
        return self

    def recover_async(
        self, recovery: Callable[[Sequence[ValidationError]], Awaitable[TResult]]
    ) -> PendingValidatedResult[TResult]:
        """RESULT:OP-RECOVER-ASYNC"""

        async def recovered() -> ValidatedResult[TResult]:
            if self._recoverable:
                return ValidatedResult.success(await recovery(self.validation_results))
            return self

        return PendingValidatedResult(recovered())

    def tap(self, action: Callable[[TResult], None]) -> ValidatedResult[TResult]:
        """RESULT:OP-TAP"""
        if self.is_success:
            action(cast(TResult, self.value))
        return self

    def tap_async(
        self, action: Callable[[TResult], Awaitable[None]]
    ) -> PendingValidatedResult[TResult]:
        """RESULT:OP-TAP-ASYNC"""

        async def tapped() -> ValidatedResult[TResult]:
            if self.is_success:
                await action(cast(TResult, self.value))
            return self

        return PendingValidatedResult(tapped())

    def tap_error(
        self, action: Callable[[Sequence[ValidationError]], None]
    ) -> ValidatedResult[TResult]:
        """RESULT:OP-TAP-ERROR"""
        if not self.is_success:
            action(self.validation_results)
        return self

    def tap_error_async(
        self, action: Callable[[Sequence[ValidationError]], Awaitable[None]]
    ) -> PendingValidatedResult[TResult]:
        """RESULT:OP-TAP-ERROR-ASYNC"""

        async def tapped() -> ValidatedResult[TResult]:
            if not self.is_success:
                await action(self.validation_results)
            return self

        return PendingValidatedResult(tapped())

    def ensure(
        self,
        predicate: Callable[[TResult], bool],
        error_factory: Callable[[], ValidationError],
    ) -> ValidatedResult[TResult]:
        """RESULT:OP-ENSURE"""
        return self.ensure_from_value(predicate, lambda _: error_factory())

    def ensure_from_value(
        self,
        predicate: Callable[[TResult], bool],
        error_factory: Callable[[TResult], ValidationError],
    ) -> ValidatedResult[TResult]:
        """RESULT:OP-ENSURE-FROM-VALUE"""
        if not self.is_success:
            return self
        value = cast(TResult, self.value)
        if predicate(value):
            return self
        return ValidatedResult.failure(error_factory(value))

    def value_or_default(self, fallback: TResult) -> TResult:
        """RESULT:OP-VALUE-OR-DEFAULT"""
        return cast(TResult, self.value) if self.is_success else fallback

    def value_or_else(
        self, fallback: Callable[[Sequence[ValidationError]], TResult]
    ) -> TResult:
        """RESULT:OP-VALUE-OR-ELSE"""
        return self.match_(lambda value: value, fallback)

    @property
    def _recoverable(self) -> bool:
        """Only a failure with errors recovers: a failure always says why."""
        return not self.is_success and len(self.validation_results) > 0

    def _pass_on[TOut](self) -> ValidatedResult[TOut]:
        """The failure of another type that a failure passes on, with its errors."""
        return ValidatedResult(False, None, self.validation_results)
