#[derive(Debug, Clone, PartialEq)]
pub struct Options {
    // The state goes here.
}

impl Options {
    pub fn new() -> Self {
        todo!()
    }

    pub fn count(&self) -> i32 {
        todo!()
    }

    pub fn with_count(self, count: i32) -> Self {
        let _ = count;
        todo!()
    }

    pub fn note(&self) -> Option<&str> {
        todo!()
    }

    pub fn with_note(self, note: Option<String>) -> Self {
        let _ = note;
        todo!()
    }
}

impl Default for Options {
    fn default() -> Self {
        Self::new()
    }
}
