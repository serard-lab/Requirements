#[derive(Debug)]
pub struct Failure {
    // The state goes here.
}

impl Failure {
    pub fn new(message: String) -> Self {
        let _ = message;
        todo!()
    }
}

impl std::fmt::Display for Failure {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        let _ = formatter;
        todo!()
    }
}

impl std::error::Error for Failure {}
