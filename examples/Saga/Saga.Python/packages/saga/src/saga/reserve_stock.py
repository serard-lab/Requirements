from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class ReserveStock:
    order_id: str
