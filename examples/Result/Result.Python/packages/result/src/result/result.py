from collections.abc import Awaitable, Callable
from dataclasses import dataclass, replace
from typing import Any, Self, cast

from .i_result import IResult
from .typed_result import TypedResult
from .validated_result import ValidatedResult


@dataclass(frozen=True, slots=True)
class Result(IResult):
    """A success or a failure without a value.

    It also gathers the functions that make results of the other kinds. Two
    results with the same state are equal.
    """

    _is_success: bool

    @property
    def is_success(self) -> bool:
        return self._is_success

    def with_is_success(self, is_success: bool) -> Self:
        return replace(self, _is_success=is_success)

    @property
    def is_failure(self) -> bool:
        return not self.is_success

    @staticmethod
    def success() -> Result:
        """RESULT:OP-SUCCESS"""
        return Result(True)

    @staticmethod
    def failure() -> Result:
        """RESULT:OP-FAILURE"""
        return Result(False)

    def match_[TMatch](
        self, on_success: Callable[[], TMatch], on_failure: Callable[[], TMatch]
    ) -> TMatch:
        """RESULT:OP-MATCH-PLAIN"""
        return on_success() if self.is_success else on_failure()

    async def match_async[TMatch](
        self,
        on_success: Callable[[], Awaitable[TMatch]],
        on_failure: Callable[[], Awaitable[TMatch]],
    ) -> TMatch:
        """RESULT:OP-MATCH-ASYNC-PLAIN"""
        return await self.match_(on_success, on_failure)

    @staticmethod
    def combine2[T1, T2](
        r1: ValidatedResult[T1], r2: ValidatedResult[T2]
    ) -> ValidatedResult[tuple[T1, T2]]:
        """RESULT:OP-COMBINE-2"""
        return _combine(r1, r2)

    @staticmethod
    def combine3[T1, T2, T3](
        r1: ValidatedResult[T1], r2: ValidatedResult[T2], r3: ValidatedResult[T3]
    ) -> ValidatedResult[tuple[T1, T2, T3]]:
        """RESULT:OP-COMBINE-3"""
        return _combine(r1, r2, r3)

    @staticmethod
    def combine4[T1, T2, T3, T4](
        r1: ValidatedResult[T1],
        r2: ValidatedResult[T2],
        r3: ValidatedResult[T3],
        r4: ValidatedResult[T4],
    ) -> ValidatedResult[tuple[T1, T2, T3, T4]]:
        """RESULT:OP-COMBINE-4"""
        return _combine(r1, r2, r3, r4)

    @staticmethod
    def combine5[T1, T2, T3, T4, T5](
        r1: ValidatedResult[T1],
        r2: ValidatedResult[T2],
        r3: ValidatedResult[T3],
        r4: ValidatedResult[T4],
        r5: ValidatedResult[T5],
    ) -> ValidatedResult[tuple[T1, T2, T3, T4, T5]]:
        """RESULT:OP-COMBINE-5"""
        return _combine(r1, r2, r3, r4, r5)

    @staticmethod
    def combine6[T1, T2, T3, T4, T5, T6](
        r1: ValidatedResult[T1],
        r2: ValidatedResult[T2],
        r3: ValidatedResult[T3],
        r4: ValidatedResult[T4],
        r5: ValidatedResult[T5],
        r6: ValidatedResult[T6],
    ) -> ValidatedResult[tuple[T1, T2, T3, T4, T5, T6]]:
        """RESULT:OP-COMBINE-6"""
        return _combine(r1, r2, r3, r4, r5, r6)

    @staticmethod
    def combine7[T1, T2, T3, T4, T5, T6, T7](
        r1: ValidatedResult[T1],
        r2: ValidatedResult[T2],
        r3: ValidatedResult[T3],
        r4: ValidatedResult[T4],
        r5: ValidatedResult[T5],
        r6: ValidatedResult[T6],
        r7: ValidatedResult[T7],
    ) -> ValidatedResult[tuple[T1, T2, T3, T4, T5, T6, T7]]:
        """RESULT:OP-COMBINE-7"""
        return _combine(r1, r2, r3, r4, r5, r6, r7)

    @staticmethod
    def from_try[TResult, TError: Exception](
        error_class: type[TError], factory: Callable[[], TResult]
    ) -> TypedResult[TResult, TError]:
        """RESULT:OP-FROM-TRY

        Python checks no type argument at run time, so the class of the expected
        error is given as a value. An error of that class, or of a subclass,
        becomes a failure; any other error goes on to the caller unchanged.
        """
        try:
            return TypedResult.success(factory())
        except error_class as error:
            return TypedResult.failure(error)

    @staticmethod
    async def from_try_async[TResult, TError: Exception](
        error_class: type[TError], factory: Callable[[], Awaitable[TResult]]
    ) -> TypedResult[TResult, TError]:
        """RESULT:OP-FROM-TRY-ASYNC

        As from_try, for an error that the factory or its awaitable raises.
        """
        try:
            return TypedResult.success(await factory())
        except error_class as error:
            return TypedResult.failure(error)


def _combine[T](*results: ValidatedResult[Any]) -> ValidatedResult[T]:
    """A success with the values of every result when they all succeed, otherwise a
    failure with the errors of every failed result, in order.

    The caller says which tuple the values make: Python cannot spell a tuple of any
    length whose items have their own types.
    """
    if all(result.is_success for result in results):
        return ValidatedResult.success(cast(T, tuple(r.value for r in results)))
    errors = tuple(error for r in results for error in r.validation_results)
    return ValidatedResult(False, None, errors)
