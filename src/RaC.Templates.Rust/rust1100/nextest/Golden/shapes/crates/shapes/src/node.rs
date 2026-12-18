#[derive(Debug, Clone, PartialEq)]
pub struct Node {
    pub value: f64,
    pub next: Option<Box<Node>>,
}
