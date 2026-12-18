use result::TypedResult;

use crate::CancellationToken;
use crate::IBuilder;
use crate::Reference;

/// A builder whose build returns the object or an error of a type that it chooses. Every
/// [`crate::AbstractResultBuilder`] is one.
#[allow(async_fn_in_trait)]
pub trait IResultBuilder<TResult: Clone, TError: Clone + std::error::Error>: IBuilder {
    async fn build_result_async(
        &self,
        cancellation_token: Option<&CancellationToken>,
    ) -> TypedResult<TResult, TError>;

    fn result_reference(&self) -> Reference<TypedResult<TResult, TError>>;
}
