from .order_cancelled import OrderCancelled
from .order_confirmed import OrderConfirmed
from .order_placed import OrderPlaced
from .payment_rejected import PaymentRejected
from .stock_released import StockReleased
from .stock_reserved import StockReserved

type IEvent = (
    OrderCancelled
    | OrderConfirmed
    | OrderPlaced
    | PaymentRejected
    | StockReleased
    | StockReserved
)
