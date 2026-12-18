/// Why a value is not valid: a message, and the members that it concerns. It stands for the `ValidationResult` of .NET's
/// DataAnnotations, which the C# product uses.
#[derive(Debug, Clone, PartialEq, Eq, Hash, Default)]
pub struct ValidationError {
    pub error_message: Option<String>,
    pub member_names: Vec<String>,
}

impl ValidationError {
    /// An error with a message and the members that it concerns.
    pub fn new(
        error_message: impl Into<String>,
        member_names: impl IntoIterator<Item = impl Into<String>>,
    ) -> Self {
        Self {
            error_message: Some(error_message.into()),
            member_names: member_names.into_iter().map(Into::into).collect(),
        }
    }
}
