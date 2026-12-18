from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class RequestPayment:
    order_id: str
    attempt: int
