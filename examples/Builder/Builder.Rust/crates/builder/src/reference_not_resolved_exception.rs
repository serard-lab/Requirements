/// The error of reading a reference that is not resolved yet. A panic carries it, as C# throws it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ReferenceNotResolvedException {
    message: String,
}

impl ReferenceNotResolvedException {
    pub fn new(message: String) -> Self {
        Self { message }
    }
}

impl std::fmt::Display for ReferenceNotResolvedException {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.message)
    }
}

impl std::error::Error for ReferenceNotResolvedException {}
