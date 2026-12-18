from collections.abc import Callable, Sequence
from typing import Protocol


class INamed[T](Protocol):
    @property
    def name(self) -> str: ...

    @property
    def nick(self) -> str | None: ...

    @nick.setter
    def nick(self, nick: str | None) -> None: ...

    def rename(self, name: str) -> None: ...

    def visit(self, each: Callable[[T], bool]) -> Sequence[T]: ...
