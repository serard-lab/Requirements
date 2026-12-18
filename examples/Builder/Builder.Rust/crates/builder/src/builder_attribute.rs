/// What `#[builder(...)]` says about a type that derives `Builder`: the error of a typed build, and how the builder
/// makes the object. The derive reads the attribute from the source; this value describes it.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct BuilderAttribute {
    /// The full name of the error type of a typed build, or None for a build that fails with validation errors.
    pub exception: Option<&'static str>,
    /// "" or "init" for a struct expression, "ctor" for `new`, "factory:<name>" for a function of the type, and
    /// "custom" for a builder whose hooks make the object.
    pub instantiation: String,
}
