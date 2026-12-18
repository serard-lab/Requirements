from asyncio import Event
from typing import Protocol

from result import TypedResult

from .i_builder import IBuilder
from .reference import Reference


class IResultBuilder[TResult, TError: Exception](IBuilder, Protocol):
    async def build_result_async(
        self, cancellation_token: Event | None = None
    ) -> TypedResult[TResult, TError]: ...

    def result_reference(self) -> Reference[TypedResult[TResult, TError]]: ...
