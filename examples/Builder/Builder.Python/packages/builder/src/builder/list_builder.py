from asyncio import Event
from collections.abc import Callable
from typing import Any, Self, cast

from .abstract_builder import AbstractBuilder
from .visited_objects import VisitedObjects


class ListBuilder[T, TBuilder: AbstractBuilder[Any]]:
    """Builds a list from values and from builders of its items: the values first,
    then the items that the builders build, each in the order it came in.

    Python checks no type argument, so the list takes the class of its builders,
    which add_configured makes.
    """

    __slots__ = ("_builder_class", "_builders", "_values")

    def __init__(self, builder_class: type[TBuilder]) -> None:
        self._builder_class = builder_class
        self._values: list[T] = []
        self._builders: list[TBuilder] = []

    def add(self, value: T) -> Self:
        """BUILDER:OP-LIST-BUILDER-ADD"""
        self._values.append(value)
        return self

    def add_configured(self, configure: Callable[[TBuilder], object]) -> Self:
        """BUILDER:OP-LIST-BUILDER-ADD-CONFIGURED"""
        builder = self._builder_class()
        configure(builder)
        return self.add_builder(builder)

    def add_builder(self, builder: TBuilder) -> Self:
        """BUILDER:OP-LIST-BUILDER-ADD-BUILDER"""
        self._builders.append(builder)
        return self

    async def build_async(
        self, visited_objects: VisitedObjects, cancellation_token: Event | None = None
    ) -> list[T]:
        """BUILDER:OP-LIST-BUILDER-BUILD

        Raises:
            RuntimeError: When a builder fails.
            ReferenceNotResolvedException: When a builder that the visited objects
                hold is not built yet.
        """
        items = list(self._values)
        for builder in self._builders:
            built = await builder.build_async(visited_objects, cancellation_token)
            items.append(cast(T, built.value_or_throw().resolved()))
        return items
