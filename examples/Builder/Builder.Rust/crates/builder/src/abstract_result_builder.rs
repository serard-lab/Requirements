use result::TypedResult;
use result::ValidatedResult;

use crate::AbstractBuilder;
use crate::AbstractBuilderState;
use crate::CancellationToken;
use crate::IResultBuilder;
use crate::Reference;
use crate::ValidationResult;

/// A builder whose build fails with an error of a type that it chooses, as C#'s `AbstractBuilder<T, TException>`. It
/// is an [`AbstractBuilder`] too. Its `build_exception` should return its typed error: C# seals it so, and Rust cannot.
///
/// build_result_async: BUILDER:OP-BUILD-TYPED
#[allow(async_fn_in_trait)]
pub trait AbstractResultBuilder<TException>: AbstractBuilder
where
    TException: Clone + std::error::Error,
{
    /// The error that stands for a failed validation.
    fn typed_build_exception(
        &self,
        validation_result: &ValidatedResult<ValidationResult>,
    ) -> TException;

    /// Makes the object. The builder's validation succeeded before.
    async fn instantiate_async(
        &self,
        cancellation_token: Option<&CancellationToken>,
    ) -> TypedResult<Self::Class, TException>;
}

impl<TBuilder, TException> IResultBuilder<TBuilder::Class, TException> for TBuilder
where
    TBuilder: AbstractResultBuilder<TException>,
    TException: Clone + std::error::Error,
{
    /// Validates, then instantiates: a typed build neither holds the build lock nor resolves the reference.
    async fn build_result_async(
        &self,
        cancellation_token: Option<&CancellationToken>,
    ) -> TypedResult<TBuilder::Class, TException> {
        let validation = self.validate_async(cancellation_token).await;
        if AbstractBuilderState::<TBuilder::Class>::has_validation_errors(&validation) {
            return TypedResult::failure(self.typed_build_exception(&validation));
        }
        self.instantiate_async(cancellation_token).await
    }

    /// # Panics
    ///
    /// Always, as C#'s `NotImplementedException`: a typed build has no reference.
    fn result_reference(&self) -> Reference<TypedResult<TBuilder::Class, TException>> {
        unimplemented!("A typed build has no reference.")
    }
}
