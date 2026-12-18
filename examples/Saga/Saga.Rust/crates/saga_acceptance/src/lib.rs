//! What the acceptance tests share, as the specification's `OrderFixture`. The tests are in tests/acceptance, one
//! module per criterion.

use saga::{
    ICommand, IEvent, IMessage, OrderCancelled, OrderContext, OrderPlaced, OrderSaga,
    PaymentRejected, ReleaseStock, RequestPayment, ReserveStock, StockReleased, StockReserved,
};

/// The order of every check.
pub const ORDER: &str = "O42";

/// The scopes of the specification: the retry switch off, "direct", and on, "retry". A check of a feature that the
/// switch controls, or that requires one of its states, runs in the scopes where it applies.
pub const SCOPES: [bool; 2] = [false, true];

/// A new saga for the order, with the retry switch of the scope.
pub fn create(retry: bool) -> OrderSaga {
    OrderSaga::new(OrderContext {
        order_id: ORDER.to_string(),
        payment_retry: retry,
    })
}

/// A saga whose stock is reserved, and which waits for its first payment.
pub fn awaiting_payment(retry: bool) -> OrderSaga {
    let mut saga = create(retry);
    saga.handle(&placed(ORDER, "E1"));
    saga.handle(&reserved(ORDER, "E2"));
    saga
}

pub fn placed(order: &str, event: &str) -> IEvent {
    IEvent::from(OrderPlaced {
        order_id: order.to_string(),
        event_id: event.to_string(),
    })
}

pub fn reserved(order: &str, event: &str) -> IEvent {
    IEvent::from(StockReserved {
        order_id: order.to_string(),
        event_id: event.to_string(),
    })
}

pub fn rejected(order: &str, event: &str, attempt: i32) -> IEvent {
    IEvent::from(PaymentRejected {
        order_id: order.to_string(),
        event_id: event.to_string(),
        attempt,
    })
}

pub fn released(order: &str) -> IEvent {
    IEvent::from(StockReleased {
        order_id: order.to_string(),
    })
}

/// The answer `ReserveStock(order)`.
pub fn reserve(order: &str) -> Option<IMessage> {
    Some(IMessage::from(ICommand::from(ReserveStock {
        order_id: order.to_string(),
    })))
}

/// The answer `RequestPayment(order, attempt)`.
pub fn pay(order: &str, attempt: i32) -> Option<IMessage> {
    Some(IMessage::from(ICommand::from(RequestPayment {
        order_id: order.to_string(),
        attempt,
    })))
}

/// The answer `ReleaseStock(order)`.
pub fn release(order: &str) -> Option<IMessage> {
    Some(IMessage::from(ICommand::from(ReleaseStock {
        order_id: order.to_string(),
    })))
}

/// The answer `OrderCancelled(order)`.
pub fn cancelled(order: &str) -> Option<IMessage> {
    Some(IMessage::from(IEvent::from(OrderCancelled {
        order_id: order.to_string(),
    })))
}

/// Fails the test with the criterion's reason unless the condition holds, as the specification's `Expect`.
#[macro_export]
macro_rules! expect {
    ($criterion:ty, $condition:expr) => {
        assert!($condition, "{}", <$criterion>::FAILURE)
    };
}
