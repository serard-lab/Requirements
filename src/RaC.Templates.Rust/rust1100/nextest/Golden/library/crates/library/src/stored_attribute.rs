#[derive(Debug, Clone, Default, PartialEq)]
pub struct StoredAttribute {
    pub name: Option<String>,
    pub kind: Option<&'static str>,
}
