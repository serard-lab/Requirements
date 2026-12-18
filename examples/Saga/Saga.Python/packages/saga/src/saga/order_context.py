from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class OrderContext:
    order_id: str
    payment_retry: bool
