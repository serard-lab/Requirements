#[derive(Debug, Clone, PartialEq)]
pub struct ValidationError {
    pub error_message: Option<String>,
    pub member_names: Vec<String>,
}
