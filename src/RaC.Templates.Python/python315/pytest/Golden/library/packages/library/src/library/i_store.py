from asyncio import Event
from typing import Protocol


class IStore[T](Protocol):
    async def load_async(self, token: Event | None = None) -> T: ...

    def key(self) -> str: ...
