from collections.abc import Callable, Mapping
from typing import Self, overload, override

from .member_name import MemberName

type Comparer = Callable[[MemberName, MemberName], bool]


def _by_value(value1: MemberName, value2: MemberName) -> bool:
    return value1 == value2


class FailuresDictionary(dict[MemberName, list[Exception]]):
    """The errors of a build, by member.

    It compares member names with a comparer, by value unless another is given, as
    C#'s Dictionary compares with an equality comparer. Reading, writing, removing
    and testing a key go through the comparer.
    """

    __slots__ = ("_comparer",)

    def __init__(
        self,
        dictionary: Mapping[MemberName, list[Exception]] | None = None,
        comparer: Comparer = _by_value,
    ) -> None:
        super().__init__()
        self._comparer = comparer
        for key, value in (dictionary or {}).items():
            self[key] = value

    @classmethod
    def with_dictionary(cls, dictionary: dict[MemberName, list[Exception]]) -> Self:
        """A dictionary with the entries of another."""
        return cls(dictionary)

    @classmethod
    def with_comparer(cls, comparer: Callable[[MemberName, MemberName], bool]) -> Self:
        """An empty dictionary that compares member names with a comparer."""
        return cls(None, comparer)

    @classmethod
    def with_capacity(cls, capacity: int) -> Self:
        """An empty dictionary. A Python dict has no capacity, so it is only a hint."""
        del capacity
        return cls()

    @classmethod
    def with_dictionary_and_comparer(
        cls,
        dictionary: dict[MemberName, list[Exception]],
        comparer: Callable[[MemberName, MemberName], bool],
    ) -> Self:
        return cls(dictionary, comparer)

    @classmethod
    def with_capacity_and_comparer(
        cls, capacity: int, comparer: Callable[[MemberName, MemberName], bool]
    ) -> Self:
        del capacity
        return cls(None, comparer)

    @override
    def __getitem__(self, key: MemberName) -> list[Exception]:
        return super().__getitem__(self._key(key))

    @override
    def __setitem__(self, key: MemberName, value: list[Exception]) -> None:
        super().__setitem__(self._key(key), value)

    @override
    def __delitem__(self, key: MemberName) -> None:
        super().__delitem__(self._key(key))

    @override
    def __contains__(self, key: object) -> bool:
        return isinstance(key, MemberName) and super().__contains__(self._key(key))

    @overload
    def get(
        self, key: MemberName, default: None = None, /
    ) -> list[Exception] | None: ...
    @overload
    def get(self, key: MemberName, default: list[Exception], /) -> list[Exception]: ...
    @overload
    def get[T](self, key: MemberName, default: T, /) -> list[Exception] | T: ...
    @override
    def get[T](
        self, key: MemberName, default: list[Exception] | T | None = None, /
    ) -> list[Exception] | T | None:
        return super().get(self._key(key), default)

    def _key(self, key: MemberName) -> MemberName:
        """The key of the dictionary that equals a member name, or the member name."""
        return next((known for known in self.keys() if self._comparer(known, key)), key)
