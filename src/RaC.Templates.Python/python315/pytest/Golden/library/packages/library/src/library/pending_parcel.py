from collections.abc import Awaitable, Generator

lazy from .parcel import Parcel


class PendingParcel[T](Awaitable[Parcel[T]]):
    # The state goes here.

    def __init__(self, value: Awaitable[Parcel[T]]) -> None:
        raise NotImplementedError

    async def open_async(self) -> T:
        """LIBRARY:OP-OPEN"""
        raise NotImplementedError("LIBRARY:OP-OPEN")

    def __await__(self) -> Generator[object, None, Parcel[T]]:
        raise NotImplementedError
