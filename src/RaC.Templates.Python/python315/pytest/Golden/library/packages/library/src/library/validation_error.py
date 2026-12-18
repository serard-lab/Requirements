from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class ValidationError:
    error_message: str | None
    member_names: tuple[str, ...]
