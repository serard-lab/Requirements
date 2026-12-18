from collections.abc import Iterable
from dataclasses import dataclass


@dataclass(frozen=True, slots=True, init=False)
class ValidationError:
    """Why a value is not valid: a message, and the members that it concerns.

    It stands for the ValidationResult of .NET's DataAnnotations, which the C#
    product uses. It never changes once made: it keeps its own copy of the member
    names. Two errors with the same message and members are equal.
    """

    error_message: str | None
    member_names: tuple[str, ...]

    def __init__(
        self, error_message: str | None, member_names: Iterable[str] = ()
    ) -> None:
        object.__setattr__(self, "error_message", error_message)
        object.__setattr__(self, "member_names", tuple(member_names))

    def __str__(self) -> str:
        return f"{self.error_message or ''} ({', '.join(self.member_names)})"
