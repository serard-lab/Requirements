use crate::ICommand;
use crate::IEvent;
use crate::IMessage;
use crate::OrderCancelled;
use crate::OrderContext;
use crate::ReleaseStock;
use crate::RequestPayment;
use crate::ReserveStock;

/// A single in-memory order session. The caller serializes delivery for each order.
#[derive(Debug)]
pub struct OrderSaga {
    context: OrderContext,
    reserved: bool,
    attempt: i32,
    releasing: bool,
    cancelled: bool,
}

impl OrderSaga {
    pub fn new(context: OrderContext) -> Self {
        Self {
            context,
            reserved: false,
            attempt: 0,
            releasing: false,
            cancelled: false,
        }
    }

    pub fn with_order_id_and_retry_enabled(order_id: String, retry_enabled: bool) -> Self {
        Self::new(OrderContext {
            order_id,
            payment_retry: retry_enabled,
        })
    }

    /// SAGA:OP-HANDLE
    ///
    /// The message that the event calls for, or None when the event concerns another order, comes again or comes
    /// too late.
    pub fn handle(&mut self, message: &IEvent) -> Option<IMessage> {
        let order_id = &self.context.order_id;
        match message {
            IEvent::OrderPlaced(placed) if placed.order_id == *order_id && !self.reserved => {
                self.reserved = true;
                Some(command(ReserveStock {
                    order_id: order_id.clone(),
                }))
            }
            IEvent::StockReserved(stock)
                if stock.order_id == *order_id && self.reserved && self.attempt == 0 =>
            {
                self.attempt = 1;
                Some(command(RequestPayment {
                    order_id: order_id.clone(),
                    attempt: self.attempt,
                }))
            }
            IEvent::PaymentRejected(rejected)
                if rejected.order_id == *order_id
                    && self.attempt > 0
                    && rejected.attempt == self.attempt
                    && !self.releasing =>
            {
                if self.context.payment_retry && self.attempt == 1 {
                    self.attempt += 1;
                    return Some(command(RequestPayment {
                        order_id: order_id.clone(),
                        attempt: self.attempt,
                    }));
                }
                self.releasing = true;
                Some(command(ReleaseStock {
                    order_id: order_id.clone(),
                }))
            }
            IEvent::StockReleased(release)
                if release.order_id == *order_id && self.releasing && !self.cancelled =>
            {
                self.cancelled = true;
                Some(IMessage::from(IEvent::from(OrderCancelled {
                    order_id: order_id.clone(),
                })))
            }
            _ => None,
        }
    }
}

/// A command as a message.
fn command(command: impl Into<ICommand>) -> IMessage {
    IMessage::from(command.into())
}
