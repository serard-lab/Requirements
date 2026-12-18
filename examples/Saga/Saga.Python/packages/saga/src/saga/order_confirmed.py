from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class OrderConfirmed:
    order_id: str
