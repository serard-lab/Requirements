from abc import ABC, abstractmethod
from asyncio import Event

from .i_store import IStore


class AbstractStore[T](IStore[T], ABC):
    # The state goes here.

    async def load_async(self, token: Event | None = None) -> T:
        """LIBRARY:OP-LOAD"""
        raise NotImplementedError("LIBRARY:OP-LOAD")

    def key(self) -> str:
        raise NotImplementedError

    async def _save_async(self, value: T, token: Event | None = None) -> None:
        raise NotImplementedError

    @abstractmethod
    def _check(self, value: T) -> Exception: ...

    @staticmethod
    def _describe(value: object | None) -> str:
        raise NotImplementedError
