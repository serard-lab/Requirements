//! Immutable results that replace exceptions and null with explicit, composable success and failure values.

mod i_result;
mod pending_typed_result;
mod pending_validated_result;
mod result;
mod typed_result;
mod validated_result;
mod validation_error;

pub use i_result::IResult;
pub use pending_typed_result::PendingTypedResult;
pub use pending_validated_result::PendingValidatedResult;
pub use result::Result;
pub use typed_result::TypedResult;
pub use validated_result::ValidatedResult;
pub use validation_error::ValidationError;
