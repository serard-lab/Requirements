from asyncio import Event
from typing import final, override

from .abstract_store import AbstractStore
from .i_typed_store import ITypedStore


class AbstractTypedStore[T, TError: Exception](
    AbstractStore[T], ITypedStore[T, TError]
):
    # The state goes here.

    @override
    async def load_async(self, token: Event | None = None) -> T:
        raise NotImplementedError

    @final
    @override
    def _check(self, value: T) -> Exception:
        raise NotImplementedError

    def typed_key(self) -> tuple[str, int]:
        raise NotImplementedError
