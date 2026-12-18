from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class StockReserved:
    order_id: str
    event_id: str
