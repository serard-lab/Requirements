from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class MemberName:
    """A member that a validation error is about: its name, and the class that
    declares it. Two member names are equal when both are, as C#'s records compare.
    """

    name: str
    declaring_type: type[object]

    def __str__(self) -> str:
        return f"{self.declaring_type.__name__}.{self.name}"
