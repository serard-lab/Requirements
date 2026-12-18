/// A member that a validation error is about: its name, and the full name of the type that declares it.
#[derive(Debug, Clone, PartialEq, Eq, Hash)]
pub struct MemberName {
    pub name: String,
    /// The full name of the type, as `std::any::type_name` gives it.
    pub declaring_type: &'static str,
}

impl MemberName {
    pub fn new(name: impl Into<String>, declaring_type: &'static str) -> Self {
        Self {
            name: name.into(),
            declaring_type,
        }
    }

    /// The member of a type: `MemberName::of::<Item>("Name")`.
    pub fn of<TDeclaring: ?Sized>(name: impl Into<String>) -> Self {
        Self::new(name, std::any::type_name::<TDeclaring>())
    }
}

impl std::fmt::Display for MemberName {
    /// The full name of the member: `crate::Item.Name`.
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        write!(formatter, "{}.{}", self.declaring_type, self.name)
    }
}
