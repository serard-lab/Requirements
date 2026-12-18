from collections.abc import Callable
from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class Result[T, E]:
    # The state goes here.

    @property
    def is_ok(self) -> bool:
        raise NotImplementedError

    @property
    def value(self) -> T:
        raise NotImplementedError

    @property
    def error(self) -> E:
        raise NotImplementedError

    @staticmethod
    def ok(value: T) -> Result[T, E]:
        raise NotImplementedError

    @staticmethod
    def err(error: E) -> Result[T, E]:
        raise NotImplementedError

    def map[U](self, transform: Callable[[T], U]) -> Result[U, E]:
        """RESULT:OP-MAP"""
        raise NotImplementedError("RESULT:OP-MAP")
