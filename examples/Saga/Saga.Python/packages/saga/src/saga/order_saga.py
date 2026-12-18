from typing import Self

from .i_event import IEvent
from .i_message import IMessage
from .order_cancelled import OrderCancelled
from .order_context import OrderContext
from .order_placed import OrderPlaced
from .payment_rejected import PaymentRejected
from .release_stock import ReleaseStock
from .request_payment import RequestPayment
from .reserve_stock import ReserveStock
from .stock_released import StockReleased
from .stock_reserved import StockReserved


class OrderSaga:
    """A single in-memory order session. The caller serializes delivery for each order."""

    def __init__(self, context: OrderContext) -> None:
        self._context = context
        self._reserved = False
        self._attempt = 0
        self._releasing = False
        self._cancelled = False

    @classmethod
    def with_order_id_and_retry_enabled(
        cls, order_id: str, retry_enabled: bool
    ) -> Self:
        return cls(OrderContext(order_id, retry_enabled))

    def handle(self, message: IEvent) -> IMessage | None:
        """SAGA:OP-HANDLE

        The message that the event calls for, or None when the event concerns another order, comes again or comes
        too late.
        """
        order_id = self._context.order_id
        match message:
            case OrderPlaced() if message.order_id == order_id and not self._reserved:
                self._reserved = True
                return ReserveStock(order_id)
            case StockReserved() if (
                message.order_id == order_id and self._reserved and self._attempt == 0
            ):
                self._attempt = 1
                return RequestPayment(order_id, self._attempt)
            case PaymentRejected() if (
                message.order_id == order_id
                and self._attempt > 0
                and message.attempt == self._attempt
                and not self._releasing
            ):
                if self._context.payment_retry and self._attempt == 1:
                    self._attempt += 1
                    return RequestPayment(order_id, self._attempt)
                self._releasing = True
                return ReleaseStock(order_id)
            case StockReleased() if (
                message.order_id == order_id and self._releasing and not self._cancelled
            ):
                self._cancelled = True
                return OrderCancelled(order_id)
            case _:
                return None
