use crate::OrderCancelled;
use crate::OrderConfirmed;
use crate::OrderPlaced;
use crate::PaymentRejected;
use crate::StockReleased;
use crate::StockReserved;

#[derive(Debug, Clone, PartialEq)]
pub enum IEvent {
    OrderCancelled(OrderCancelled),
    OrderConfirmed(OrderConfirmed),
    OrderPlaced(OrderPlaced),
    PaymentRejected(PaymentRejected),
    StockReleased(StockReleased),
    StockReserved(StockReserved),
}

impl From<OrderCancelled> for IEvent {
    fn from(value: OrderCancelled) -> Self {
        Self::OrderCancelled(value)
    }
}

impl From<OrderConfirmed> for IEvent {
    fn from(value: OrderConfirmed) -> Self {
        Self::OrderConfirmed(value)
    }
}

impl From<OrderPlaced> for IEvent {
    fn from(value: OrderPlaced) -> Self {
        Self::OrderPlaced(value)
    }
}

impl From<PaymentRejected> for IEvent {
    fn from(value: PaymentRejected) -> Self {
        Self::PaymentRejected(value)
    }
}

impl From<StockReleased> for IEvent {
    fn from(value: StockReleased) -> Self {
        Self::StockReleased(value)
    }
}

impl From<StockReserved> for IEvent {
    fn from(value: StockReserved) -> Self {
        Self::StockReserved(value)
    }
}
