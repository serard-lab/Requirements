from abc import abstractmethod
from asyncio import Event
from typing import final, override

from result import TypedResult, ValidatedResult

from .abstract_builder import AbstractBuilder
from .i_result_builder import IResultBuilder
from .reference import Reference
from .validation_result import ValidationResult


class AbstractResultBuilder[TClass, TException: Exception](
    AbstractBuilder[TClass], IResultBuilder[TClass, TException]
):
    """A builder in typed mode: its build gives the object, or an error of the
    class that it declares. A subclass makes the error from the validation, and
    makes the object."""

    async def build_result_async(
        self, cancellation_token: Event | None = None
    ) -> TypedResult[TClass, TException]:
        """BUILDER:OP-BUILD-TYPED

        Validates, then makes the object. A failed validation gives the error that
        _typed_build_exception makes.
        """
        validation_result = await self._validate_async(cancellation_token)
        if AbstractBuilder._has_validation_errors(validation_result):
            return TypedResult.failure(self._typed_build_exception(validation_result))
        return await self._instantiate_async(cancellation_token)

    @final
    @override
    def _build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> Exception:
        """The typed error, which both modes share."""
        return self._typed_build_exception(validation_result)

    @abstractmethod
    def _typed_build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> TException: ...

    @abstractmethod
    async def _instantiate_async(
        self, cancellation_token: Event | None = None
    ) -> TypedResult[TClass, TException]: ...

    def result_reference(self) -> Reference[TypedResult[TClass, TException]]:
        """The reference of the typed build, which C# declares and does not
        implement either.

        Raises:
            NotImplementedError: Always.
        """
        raise NotImplementedError("The reference of a typed build is not implemented.")
