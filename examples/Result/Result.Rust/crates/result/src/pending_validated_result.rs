use std::future::{Future, IntoFuture};
use std::pin::Pin;

use crate::ValidatedResult;
use crate::ValidationError;

/// A validated result that is still being computed, as C#'s `Task<Result<T>>`. Its methods chain steps without awaiting
/// each one, and `.await` gives the result.
pub struct PendingValidatedResult<TResult> {
    future: Pin<Box<dyn Future<Output = ValidatedResult<TResult>>>>,
}

impl<TResult> std::fmt::Debug for PendingValidatedResult<TResult> {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str("PendingValidatedResult")
    }
}

impl<TResult: Clone + 'static> PendingValidatedResult<TResult> {
    pub fn new(value: impl Future<Output = ValidatedResult<TResult>> + 'static) -> Self {
        Self {
            future: Box::pin(value),
        }
    }

    /// RESULT:OP-MAP-TASK
    pub fn map_async<TOut: Clone + 'static>(
        self,
        mapper: impl FnMut(TResult) -> TOut + 'static,
    ) -> PendingValidatedResult<TOut> {
        PendingValidatedResult::new(async move { self.future.await.map(mapper) })
    }

    /// RESULT:OP-MAP-TASK-ASYNC
    pub fn map_await_async<TOut: Clone + 'static>(
        self,
        mapper: impl AsyncFnMut(TResult) -> TOut + 'static,
    ) -> PendingValidatedResult<TOut> {
        PendingValidatedResult::new(async move { self.future.await.map_async(mapper).await })
    }

    /// RESULT:OP-BIND-TASK
    pub fn bind_async<TOut: Clone + 'static>(
        self,
        binder: impl FnMut(TResult) -> ValidatedResult<TOut> + 'static,
    ) -> PendingValidatedResult<TOut> {
        PendingValidatedResult::new(async move { self.future.await.bind(binder) })
    }

    /// RESULT:OP-BIND-TASK-ASYNC
    pub fn bind_await_async<TOut: Clone + 'static>(
        self,
        binder: impl AsyncFnMut(TResult) -> ValidatedResult<TOut> + 'static,
    ) -> PendingValidatedResult<TOut> {
        PendingValidatedResult::new(async move { self.future.await.bind_async(binder).await })
    }

    /// RESULT:OP-THEN-TASK
    pub fn then_async<TOut: Clone + 'static>(
        self,
        binder: impl FnMut(TResult) -> ValidatedResult<TOut> + 'static,
    ) -> PendingValidatedResult<TOut> {
        self.bind_async(binder)
    }

    /// RESULT:OP-RECOVER-TASK
    pub fn recover_async(
        self,
        recovery: impl FnMut(Vec<ValidationError>) -> TResult + 'static,
    ) -> Self {
        Self::new(async move { self.future.await.recover(recovery) })
    }

    /// RESULT:OP-TAP-TASK
    pub fn tap_async(self, action: impl FnMut(TResult) + 'static) -> Self {
        Self::new(async move { self.future.await.tap(action) })
    }

    /// RESULT:OP-TAP-ERROR-TASK
    pub fn tap_error_async(self, action: impl FnMut(Vec<ValidationError>) + 'static) -> Self {
        Self::new(async move { self.future.await.tap_error(action) })
    }

    /// RESULT:OP-MATCH-TASK
    pub async fn match_async<TMatch>(
        self,
        on_success: impl FnMut(TResult) -> TMatch,
        on_failure: impl FnMut(Vec<ValidationError>) -> TMatch,
    ) -> TMatch {
        self.future.await.r#match(on_success, on_failure)
    }
}

impl<TResult> IntoFuture for PendingValidatedResult<TResult> {
    type Output = ValidatedResult<TResult>;
    type IntoFuture = Pin<Box<dyn Future<Output = Self::Output>>>;

    fn into_future(self) -> Self::IntoFuture {
        self.future
    }
}
