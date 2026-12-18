import asyncio
from abc import ABC, abstractmethod
from asyncio import Event
from typing import cast

from result import ValidatedResult, ValidationError

from .i_reference_builder import IReferenceBuilder
from .reference import Reference
from .validation_result import ValidationResult
from .visited_objects import VisitedObjects


class AbstractBuilder[TClass](IReferenceBuilder[TClass], ABC):
    """A builder that validates, then makes its object once, and resolves its
    reference with it.

    Concurrent builds wait for the first one and share its reference. A subclass
    says how to validate and how to make the object, and calls this __init__.

    C#'s CancellationToken is an asyncio.Event here: a build whose event is set
    before its turn raises asyncio.CancelledError, as C# throws an
    OperationCanceledException.
    """

    def __init__(self) -> None:
        # Mangled, so that the fields of a generated builder cannot hide them.
        self.__reference: Reference[TClass] = Reference()
        self.__build_lock = asyncio.Lock()

    def reference(self) -> Reference[TClass]:
        """BUILDER:OP-REFERENCE"""
        return self.__reference

    async def build_async(
        self,
        visited_objects: VisitedObjects | None = None,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[TClass]]:
        """BUILDER:OP-BUILD

        A builder that the visited objects already hold, or whose reference is
        resolved, returns its reference at once. Otherwise the build waits for the
        builds before it, validates, then instantiates.

        Raises:
            asyncio.CancelledError: When the event is set before the build's turn.
        """
        visited = visited_objects if visited_objects is not None else VisitedObjects()
        if visited.is_visited(self, self) or self.__reference.is_resolved:
            return ValidatedResult.success(self.__reference)
        await self.__lock(cancellation_token)
        try:
            if self.__reference.is_resolved:
                return ValidatedResult.success(self.__reference)
            validation_result = await self._validate_async(cancellation_token)
            if AbstractBuilder._has_validation_errors(validation_result):
                return ValidatedResult.failure(
                    AbstractBuilder._to_failure_validation_result(validation_result)
                )
            return await self.__instantiate_and_resolve(visited, cancellation_token)
        finally:
            self.__build_lock.release()

    @staticmethod
    def _has_validation_errors(
        validation_result: ValidatedResult[ValidationResult],
    ) -> bool:
        """Whether a validation failed, or holds errors."""
        return (
            validation_result.is_failure
            or not validation_result.value_or_throw().is_success
        )

    @staticmethod
    def _to_failure_validation_result(
        validation_result: ValidatedResult[ValidationResult],
    ) -> ValidationError:
        """The error of a failed validation, or the errors that it holds, as one."""
        if validation_result.is_failure:
            return cast(ValidationError, validation_result.validation_result)
        return validation_result.value_or_throw().to_validation_error()

    @abstractmethod
    def _build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> Exception: ...

    @abstractmethod
    async def _instantiate(
        self,
        reference: Reference[TClass],
        visited_objects: VisitedObjects,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[TClass]]:
        """Makes the object. It returns the reference that it was given, resolved,
        or another resolved reference, whose object the builder's reference takes.
        """

    @abstractmethod
    async def _validate_async(
        self, cancellation_token: Event | None = None
    ) -> ValidatedResult[ValidationResult]: ...

    async def __instantiate_and_resolve(
        self, visited_objects: VisitedObjects, cancellation_token: Event | None
    ) -> ValidatedResult[Reference[TClass]]:
        instantiated = await self._instantiate(
            self.__reference, visited_objects, cancellation_token
        )
        if instantiated.is_failure:
            return instantiated
        built = instantiated.value_or_throw()
        if built is self.__reference:
            return instantiated
        if not built.is_resolved:
            return ValidatedResult.failure(
                ValidationError(
                    "Instantiate must return the provided reference or a resolved"
                    " reference."
                )
            )
        return ValidatedResult.success(self.__reference.resolve(built.resolved()))

    async def __lock(self, cancellation_token: Event | None) -> None:
        """Waits for the builds before this one. An event that is set before the
        turn of this build cancels it."""
        if cancellation_token is None:
            await self.__build_lock.acquire()
            return
        if cancellation_token.is_set():
            raise asyncio.CancelledError("The build was cancelled.")
        acquire = asyncio.ensure_future(self.__build_lock.acquire())
        cancelled = asyncio.ensure_future(cancellation_token.wait())
        try:
            await asyncio.wait(
                (acquire, cancelled), return_when=asyncio.FIRST_COMPLETED
            )
        except BaseException:
            # The task of this build was cancelled: a turn that it got goes on.
            if acquire.done() and not acquire.cancelled():
                self.__build_lock.release()
            raise
        finally:
            cancelled.cancel()
            # A Lock gives up a turn that it was about to give a cancelled waiter.
            if not acquire.done():
                acquire.cancel()
        if not acquire.done() or acquire.cancelled():
            raise asyncio.CancelledError("The build was cancelled.")
