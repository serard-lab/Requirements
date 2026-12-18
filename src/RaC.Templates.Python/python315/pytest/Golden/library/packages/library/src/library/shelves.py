from collections.abc import Iterable
from typing import Any

from .i_store import IStore


def fill[T, TStore: IStore[Any]](store: TStore, values: Iterable[T]) -> TStore:
    """LIBRARY:OP-FILL"""
    raise NotImplementedError("LIBRARY:OP-FILL")
