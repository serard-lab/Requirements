from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class OrderCancelled:
    order_id: str
