from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class Closed:
    at: int
    reason: str | None
