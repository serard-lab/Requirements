from asyncio import Event
from collections.abc import Callable
from typing import Any, Self, cast

from .abstract_builder import AbstractBuilder
from .visited_objects import VisitedObjects


class NestedDictionaryBuilder[TKey, TValue, TValueBuilder: AbstractBuilder[Any]]:
    """Builds a dictionary from values and from builders of its values.

    The last entry of a key wins, whatever its kind, and takes the place of a
    new key. A builder given for two keys builds once. Python checks no type
    argument, so the dictionary takes the class of its value builders, which
    with_configured makes.
    """

    __slots__ = ("_entries", "_value_builder_class")

    def __init__(self, value_builder_class: type[TValueBuilder]) -> None:
        self._value_builder_class = value_builder_class
        # An entry holds a value, or a builder: (True, value) or (False, builder).
        self._entries: dict[TKey, tuple[bool, TValue | TValueBuilder]] = {}

    def with_(self, key: TKey, value: TValue) -> Self:
        """BUILDER:OP-NESTED-DICTIONARY-WITH"""
        self._entries.pop(key, None)
        self._entries[key] = (True, value)
        return self

    def with_configured(
        self, key: TKey, configure: Callable[[TValueBuilder], TValueBuilder]
    ) -> Self:
        """BUILDER:OP-NESTED-DICTIONARY-WITH-CONFIGURED"""
        return self.with_builder(key, configure(self._value_builder_class()))

    def with_builder(self, key: TKey, builder: TValueBuilder) -> Self:
        """BUILDER:OP-NESTED-DICTIONARY-WITH-BUILDER"""
        self._entries.pop(key, None)
        self._entries[key] = (False, builder)
        return self

    async def build_async(
        self, visited_objects: VisitedObjects, cancellation_token: Event | None = None
    ) -> dict[TKey, TValue]:
        """BUILDER:OP-NESTED-DICTIONARY-BUILD

        Raises:
            RuntimeError: When a builder fails.
            ReferenceNotResolvedException: When a builder that the visited objects
                hold is not built yet.
        """
        built: dict[TKey, TValue] = {}
        for key, (is_value, entry) in self._entries.items():
            if is_value:
                built[key] = cast(TValue, entry)
            else:
                builder = cast(TValueBuilder, entry)
                result = await builder.build_async(visited_objects, cancellation_token)
                built[key] = cast(TValue, result.value_or_throw().resolved())
        return built
