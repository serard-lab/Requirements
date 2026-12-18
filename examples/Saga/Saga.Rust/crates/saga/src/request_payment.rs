#[derive(Debug, Clone, PartialEq)]
pub struct RequestPayment {
    pub order_id: String,
    pub attempt: i32,
}
