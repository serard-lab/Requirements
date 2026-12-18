from asyncio import Event
from typing import Protocol

from result import ValidatedResult

from .i_builder import IBuilder
from .reference import Reference
from .visited_objects import VisitedObjects


class IReferenceBuilder[TClass](IBuilder, Protocol):
    async def build_async(
        self,
        visited_objects: VisitedObjects | None = None,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[TClass]]: ...

    def reference(self) -> Reference[TClass]: ...
