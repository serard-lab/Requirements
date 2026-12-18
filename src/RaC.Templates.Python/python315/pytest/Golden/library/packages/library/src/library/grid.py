from collections.abc import Iterable, Iterator

from .validation_error import ValidationError


class Grid:
    # The state goes here.

    def __getitem__(self, key: tuple[int, int]) -> str:
        raise NotImplementedError

    def __setitem__(self, key: tuple[int, int], value: str) -> None:
        raise NotImplementedError

    def try_find(self, name: str) -> int | None:
        raise NotImplementedError

    def positions(self) -> Iterator[int]:
        raise NotImplementedError

    def pairs(self) -> Iterable[tuple[str, int | None]]:
        raise NotImplementedError

    def validate(self, kind: type[object]) -> ValidationError:
        raise NotImplementedError
