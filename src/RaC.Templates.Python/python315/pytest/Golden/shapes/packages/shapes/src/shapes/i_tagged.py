from collections.abc import Sequence
from typing import Protocol

from .color import Color


class ITagged(Protocol):
    @property
    def title(self) -> str: ...

    @property
    def tags(self) -> Sequence[str] | None: ...

    @property
    def color(self) -> Color: ...
