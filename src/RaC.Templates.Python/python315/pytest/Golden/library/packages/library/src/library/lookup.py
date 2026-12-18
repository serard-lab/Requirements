from typing import Any

from .abstract_store import AbstractStore


class Lookup[TKey, TValue, TMaker: AbstractStore[Any]]:
    # The state goes here.

    def __init__(self, maker_class: type[TMaker]) -> None:
        raise NotImplementedError

    def make(self, key: TKey) -> TMaker:
        raise NotImplementedError
