#[derive(Debug, Clone, PartialEq)]
pub struct OrderContext {
    pub order_id: String,
    pub payment_retry: bool,
}
