from dataclasses import dataclass
from typing import Self


@dataclass(frozen=True, slots=True)
class Options:
    # The state goes here.

    @property
    def count(self) -> int:
        raise NotImplementedError

    def with_count(self, count: int) -> Self:
        raise NotImplementedError

    @property
    def note(self) -> str | None:
        raise NotImplementedError

    def with_note(self, note: str | None) -> Self:
        raise NotImplementedError
