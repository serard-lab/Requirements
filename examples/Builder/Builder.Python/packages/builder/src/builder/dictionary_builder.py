from typing import Self


class DictionaryBuilder[TKey, TValue]:
    """Collects the entries of a dictionary: the last value of a key wins."""

    __slots__ = ("_entries",)

    def __init__(self) -> None:
        self._entries: dict[TKey, TValue] = {}

    def with_(self, key: TKey, value: TValue) -> Self:
        """BUILDER:OP-DICTIONARY-WITH"""
        self._entries[key] = value
        return self

    def build(self) -> dict[TKey, TValue]:
        """BUILDER:OP-DICTIONARY-BUILD"""
        return dict(self._entries)
