#[derive(Debug, Clone, PartialEq)]
pub struct Closed {
    pub at: i64,
    pub reason: Option<String>,
}
