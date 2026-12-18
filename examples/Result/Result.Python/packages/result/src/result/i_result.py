from typing import Protocol


class IResult(Protocol):
    @property
    def is_success(self) -> bool: ...

    @property
    def is_failure(self) -> bool: ...
