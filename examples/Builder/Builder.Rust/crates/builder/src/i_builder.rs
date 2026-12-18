use crate::BuilderId;

/// Any builder. Every [`crate::AbstractBuilder`] is one.
pub trait IBuilder {
    /// The identity that visited objects record the builder by.
    fn builder_id(&self) -> BuilderId;
}
