from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class PaymentRejected:
    order_id: str
    event_id: str
    attempt: int
