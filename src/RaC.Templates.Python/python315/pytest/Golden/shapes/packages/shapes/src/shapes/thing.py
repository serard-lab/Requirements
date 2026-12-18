from collections.abc import Callable, Sequence
from typing import Self

from .color import Color
from .i_event import IEvent
from .i_message import IMessage
from .i_named import INamed
from .i_tagged import ITagged
from .options import Options


class Thing[T](INamed[T]):
    # The state goes here.

    def __init__(self, item: T) -> None:
        raise NotImplementedError

    @classmethod
    def with_item_and_size_and_ratio(
        cls, item: T, size: int, ratio: float | None
    ) -> Self:
        raise NotImplementedError

    @property
    def item(self) -> T:
        raise NotImplementedError

    @property
    def last(self) -> T | None:
        raise NotImplementedError

    @property
    def size(self) -> int:
        raise NotImplementedError

    @size.setter
    def size(self, size: int) -> None:
        raise NotImplementedError

    @property
    def name(self) -> str:
        raise NotImplementedError

    @property
    def nick(self) -> str | None:
        raise NotImplementedError

    @nick.setter
    def nick(self, nick: str | None) -> None:
        raise NotImplementedError

    def rename(self, name: str) -> None:
        raise NotImplementedError

    def visit(self, each: Callable[[T], bool]) -> Sequence[T]:
        raise NotImplementedError

    def find(self, name: str) -> T | None:
        raise NotImplementedError

    def find_with_key_and_done(
        self, key: Callable[[T], str | None], done: Callable[[], None]
    ) -> Sequence[str | None] | None:
        raise NotImplementedError

    def send(self, message: IMessage) -> IEvent | None:
        """SHAPES:OP-SEND"""
        raise NotImplementedError("SHAPES:OP-SEND")

    def link(self, other: ITagged, type_: Color) -> ITagged:
        raise NotImplementedError

    @staticmethod
    def make[U](first: U, all: Sequence[U | None]) -> Options:
        raise NotImplementedError
