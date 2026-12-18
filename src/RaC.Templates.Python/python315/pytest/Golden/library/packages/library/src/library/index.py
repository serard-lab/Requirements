from collections.abc import Callable, Iterable
from typing import Self


class Index[TKey](dict[TKey, Iterable[str]]):
    # The state goes here.

    @classmethod
    def with_comparer(cls, comparer: Callable[[TKey, TKey], bool]) -> Self:
        raise NotImplementedError
