from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class ReleaseStock:
    order_id: str
