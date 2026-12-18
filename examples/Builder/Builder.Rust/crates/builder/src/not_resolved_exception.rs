/// The error of reading an item of a reference list that is not resolved yet.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct NotResolvedException {
    message: String,
}

impl NotResolvedException {
    pub fn new(message: String) -> Self {
        Self { message }
    }
}

impl std::fmt::Display for NotResolvedException {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.message)
    }
}

impl std::error::Error for NotResolvedException {}
