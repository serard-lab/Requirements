use result::Result;

use crate::BuildError;
use crate::Document;

#[derive(Debug)]
pub struct DocumentBuilder {
    // The state goes here.
}

impl DocumentBuilder {
    pub fn new() -> Self {
        todo!()
    }

    pub fn title(&self) -> Option<&str> {
        todo!()
    }

    pub fn sections(&self) -> &[String] {
        todo!()
    }

    /// BUILDER:OP-SET-TITLE
    pub fn set_title(&mut self, title: &str) -> &mut Self {
        let _ = title;
        todo!("BUILDER:OP-SET-TITLE")
    }

    /// BUILDER:OP-ADD-SECTION
    pub fn add_section(&mut self, section: &str) -> &mut Self {
        let _ = section;
        todo!("BUILDER:OP-ADD-SECTION")
    }

    /// BUILDER:OP-BUILD
    pub fn build(&mut self) -> Result<Document, BuildError> {
        todo!("BUILDER:OP-BUILD")
    }
}

impl Default for DocumentBuilder {
    fn default() -> Self {
        Self::new()
    }
}
