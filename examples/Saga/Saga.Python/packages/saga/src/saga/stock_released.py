from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class StockReleased:
    order_id: str
