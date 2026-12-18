from dataclasses import dataclass

from .color import Color
from .i_tagged import ITagged


@dataclass(frozen=True, slots=True)
class Label(ITagged):
    title: str
    tags: tuple[str, ...] | None
    color: Color
