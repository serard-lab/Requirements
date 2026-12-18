from collections.abc import Callable
from dataclasses import dataclass

lazy from .pending_parcel import PendingParcel


@dataclass(frozen=True, slots=True)
class Parcel[T]:
    content: T

    def open(self) -> T:
        raise NotImplementedError

    def wrap[U](self, map: Callable[[T], U]) -> PendingParcel[U]:
        raise NotImplementedError
