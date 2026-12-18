from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class Node:
    value: float
    next: Node | None
