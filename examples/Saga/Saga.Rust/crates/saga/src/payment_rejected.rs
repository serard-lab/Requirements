#[derive(Debug, Clone, PartialEq)]
pub struct PaymentRejected {
    pub order_id: String,
    pub event_id: String,
    pub attempt: i32,
}
