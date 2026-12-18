use std::future::{Future, IntoFuture};
use std::pin::Pin;

use crate::TypedResult;

/// A typed result that is still being computed, as C#'s `Task<Result<T, TError>>`. Its methods chain steps without
/// awaiting each one, and `.await` gives the result.
pub struct PendingTypedResult<TResult, TError> {
    future: Pin<Box<dyn Future<Output = TypedResult<TResult, TError>>>>,
}

impl<TResult, TError> std::fmt::Debug for PendingTypedResult<TResult, TError> {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str("PendingTypedResult")
    }
}

impl<TResult: Clone + 'static, TError: Clone + 'static> PendingTypedResult<TResult, TError> {
    pub fn new(value: impl Future<Output = TypedResult<TResult, TError>> + 'static) -> Self {
        Self {
            future: Box::pin(value),
        }
    }

    /// RESULT:OP-MAP-TASK-TYPED
    pub fn map_async<TOut: Clone + 'static>(
        self,
        mapper: impl FnMut(TResult) -> TOut + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        PendingTypedResult::new(async move { self.future.await.map(mapper) })
    }

    /// RESULT:OP-MAP-TASK-ASYNC-TYPED
    pub fn map_await_async<TOut: Clone + 'static>(
        self,
        mapper: impl AsyncFnMut(TResult) -> TOut + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        PendingTypedResult::new(async move { self.future.await.map_async(mapper).await })
    }

    /// RESULT:OP-BIND-TASK-TYPED
    pub fn bind_async<TOut: Clone + 'static>(
        self,
        binder: impl FnMut(TResult) -> TypedResult<TOut, TError> + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        PendingTypedResult::new(async move { self.future.await.bind(binder) })
    }

    /// RESULT:OP-BIND-TASK-ASYNC-TYPED
    pub fn bind_await_async<TOut: Clone + 'static>(
        self,
        binder: impl AsyncFnMut(TResult) -> TypedResult<TOut, TError> + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        PendingTypedResult::new(async move { self.future.await.bind_async(binder).await })
    }

    /// RESULT:OP-THEN-TASK-TYPED
    pub fn then_async<TOut: Clone + 'static>(
        self,
        binder: impl FnMut(TResult) -> TypedResult<TOut, TError> + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        self.bind_async(binder)
    }

    /// RESULT:OP-RECOVER-TASK-TYPED
    pub fn recover_async(self, recovery: impl FnMut(TError) -> TResult + 'static) -> Self {
        Self::new(async move { self.future.await.recover(recovery) })
    }

    /// RESULT:OP-TAP-TASK-TYPED
    pub fn tap_async(self, action: impl FnMut(TResult) + 'static) -> Self {
        Self::new(async move { self.future.await.tap(action) })
    }

    /// RESULT:OP-TAP-ERROR-TASK-TYPED
    pub fn tap_error_async(self, action: impl FnMut(TError) + 'static) -> Self {
        Self::new(async move { self.future.await.tap_error(action) })
    }

    /// RESULT:OP-MATCH-TASK-TYPED
    pub async fn match_async<TMatch>(
        self,
        on_success: impl FnMut(TResult) -> TMatch,
        on_failure: impl FnMut(TError) -> TMatch,
    ) -> TMatch {
        self.future.await.r#match(on_success, on_failure)
    }
}

impl<TResult, TError> IntoFuture for PendingTypedResult<TResult, TError> {
    type Output = TypedResult<TResult, TError>;
    type IntoFuture = Pin<Box<dyn Future<Output = Self::Output>>>;

    fn into_future(self) -> Self::IntoFuture {
        self.future
    }
}
