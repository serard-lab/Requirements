use std::fmt::Display;

use crate::IResult;
use crate::PendingTypedResult;

/// A success with a value, or a failure with one error of a type that the caller chooses. It never changes once made:
/// every method returns a new result.
#[derive(Debug, Clone, PartialEq, Eq, Hash)]
pub struct TypedResult<TResult, TError> {
    is_success: bool,
    value: Option<TResult>,
    error: Option<TError>,
}

/// What a result holds: the value of a success or the error of a failure.
enum State<TResult, TError> {
    Success(TResult),
    Failure(TError),
}

impl<TResult: Clone, TError: Clone> TypedResult<TResult, TError> {
    pub fn is_success(&self) -> bool {
        self.is_success
    }

    pub fn with_is_success(self, is_success: bool) -> Self {
        Self { is_success, ..self }
    }

    pub fn is_failure(&self) -> bool {
        !self.is_success
    }

    pub fn value(&self) -> Option<&TResult> {
        self.value.as_ref()
    }

    pub fn with_value(self, value: Option<TResult>) -> Self {
        Self { value, ..self }
    }

    pub fn error(&self) -> Option<&TError> {
        self.error.as_ref()
    }

    pub fn with_error(self, error: Option<TError>) -> Self {
        Self { error, ..self }
    }

    /// RESULT:OP-VALUE-OR-THROW-TYPED
    ///
    /// # Panics
    ///
    /// On a failure, which has no value. The message shows the error.
    pub fn value_or_throw(&self) -> TResult
    where
        TError: Display,
    {
        match self.state() {
            State::Success(value) => value,
            State::Failure(error) => panic!("Cannot get value from a failed result: {error}"),
        }
    }

    /// RESULT:OP-SUCCESS-TYPED
    pub fn success(value: TResult) -> Self {
        Self {
            is_success: true,
            value: Some(value),
            error: None,
        }
    }

    /// RESULT:OP-FAILURE-TYPED
    pub fn failure(error: TError) -> Self {
        Self {
            is_success: false,
            value: None,
            error: Some(error),
        }
    }

    /// The value of a success or the error of a failure.
    ///
    /// # Panics
    ///
    /// When `with_is_success`, `with_value` or `with_error` made a success without a value or a failure without an
    /// error.
    fn state(&self) -> State<TResult, TError> {
        if self.is_success {
            State::Success(self.value.clone().expect("a success has a value"))
        } else {
            State::Failure(self.error.clone().expect("a failure has an error"))
        }
    }

    /// RESULT:OP-MATCH-TYPED
    pub fn r#match<TMatch>(
        &self,
        mut on_success: impl FnMut(TResult) -> TMatch,
        mut on_failure: impl FnMut(TError) -> TMatch,
    ) -> TMatch {
        match self.state() {
            State::Success(value) => on_success(value),
            State::Failure(error) => on_failure(error),
        }
    }

    /// RESULT:OP-MATCH-ASYNC-TYPED
    pub async fn match_async<TMatch>(
        &self,
        mut on_success: impl AsyncFnMut(TResult) -> TMatch,
        mut on_failure: impl AsyncFnMut(TError) -> TMatch,
    ) -> TMatch {
        match self.state() {
            State::Success(value) => on_success(value).await,
            State::Failure(error) => on_failure(error).await,
        }
    }

    /// RESULT:OP-MAP-TYPED
    pub fn map<TOut: Clone>(
        &self,
        mut mapper: impl FnMut(TResult) -> TOut,
    ) -> TypedResult<TOut, TError> {
        match self.state() {
            State::Success(value) => TypedResult::success(mapper(value)),
            State::Failure(error) => TypedResult::failure(error),
        }
    }

    /// RESULT:OP-BIND-TYPED
    pub fn bind<TOut: Clone>(
        &self,
        mut binder: impl FnMut(TResult) -> TypedResult<TOut, TError>,
    ) -> TypedResult<TOut, TError> {
        match self.state() {
            State::Success(value) => binder(value),
            State::Failure(error) => TypedResult::failure(error),
        }
    }

    /// RESULT:OP-THEN-TYPED
    pub fn then<TOut: Clone>(
        &self,
        binder: impl FnMut(TResult) -> TypedResult<TOut, TError>,
    ) -> TypedResult<TOut, TError> {
        self.bind(binder)
    }

    /// RESULT:OP-RECOVER-TYPED
    pub fn recover(&self, mut recovery: impl FnMut(TError) -> TResult) -> Self {
        match self.state() {
            State::Success(_) => self.clone(),
            State::Failure(error) => Self::success(recovery(error)),
        }
    }

    /// RESULT:OP-TAP-TYPED
    pub fn tap(&self, mut action: impl FnMut(TResult)) -> Self {
        if let State::Success(value) = self.state() {
            action(value);
        }
        self.clone()
    }

    /// RESULT:OP-TAP-ERROR-TYPED
    pub fn tap_error(&self, mut action: impl FnMut(TError)) -> Self {
        if let State::Failure(error) = self.state() {
            action(error);
        }
        self.clone()
    }

    /// RESULT:OP-VALUE-OR-DEFAULT-TYPED
    pub fn value_or_default(&self, fallback: TResult) -> TResult {
        match self.state() {
            State::Success(value) => value,
            State::Failure(_) => fallback,
        }
    }

    /// RESULT:OP-VALUE-OR-ELSE-TYPED
    pub fn value_or_else(&self, mut fallback: impl FnMut(TError) -> TResult) -> TResult {
        match self.state() {
            State::Success(value) => value,
            State::Failure(error) => fallback(error),
        }
    }
}

/// The async forms. Each returns a pending result, which owns what it needs until it is awaited.
impl<TResult: Clone + 'static, TError: Clone + 'static> TypedResult<TResult, TError> {
    /// RESULT:OP-MAP-ASYNC-TYPED
    pub fn map_async<TOut: Clone + 'static>(
        &self,
        mut mapper: impl AsyncFnMut(TResult) -> TOut + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        let result = self.clone();
        PendingTypedResult::new(async move {
            match result.state() {
                State::Success(value) => TypedResult::success(mapper(value).await),
                State::Failure(error) => TypedResult::failure(error),
            }
        })
    }

    /// RESULT:OP-BIND-ASYNC-TYPED
    pub fn bind_async<TOut: Clone + 'static>(
        &self,
        mut binder: impl AsyncFnMut(TResult) -> TypedResult<TOut, TError> + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        let result = self.clone();
        PendingTypedResult::new(async move {
            match result.state() {
                State::Success(value) => binder(value).await,
                State::Failure(error) => TypedResult::failure(error),
            }
        })
    }

    /// RESULT:OP-THEN-ASYNC-TYPED
    pub fn then_async<TOut: Clone + 'static>(
        &self,
        binder: impl AsyncFnMut(TResult) -> TypedResult<TOut, TError> + 'static,
    ) -> PendingTypedResult<TOut, TError> {
        self.bind_async(binder)
    }

    /// RESULT:OP-RECOVER-ASYNC-TYPED
    pub fn recover_async(
        &self,
        mut recovery: impl AsyncFnMut(TError) -> TResult + 'static,
    ) -> PendingTypedResult<TResult, TError> {
        let result = self.clone();
        PendingTypedResult::new(async move {
            match result.state() {
                State::Success(_) => result,
                State::Failure(error) => Self::success(recovery(error).await),
            }
        })
    }

    /// RESULT:OP-TAP-ASYNC-TYPED
    pub fn tap_async(
        &self,
        mut action: impl AsyncFnMut(TResult) + 'static,
    ) -> PendingTypedResult<TResult, TError> {
        let result = self.clone();
        PendingTypedResult::new(async move {
            if let State::Success(value) = result.state() {
                action(value).await;
            }
            result
        })
    }

    /// RESULT:OP-TAP-ERROR-ASYNC-TYPED
    pub fn tap_error_async(
        &self,
        mut action: impl AsyncFnMut(TError) + 'static,
    ) -> PendingTypedResult<TResult, TError> {
        let result = self.clone();
        PendingTypedResult::new(async move {
            if let State::Failure(error) = result.state() {
                action(error).await;
            }
            result
        })
    }
}

impl<TResult: Clone, TError: Clone> IResult for TypedResult<TResult, TError> {
    fn is_success(&self) -> bool {
        Self::is_success(self)
    }

    fn is_failure(&self) -> bool {
        Self::is_failure(self)
    }
}
