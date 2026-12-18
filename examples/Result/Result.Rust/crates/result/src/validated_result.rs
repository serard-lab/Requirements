use crate::IResult;
use crate::PendingValidatedResult;
use crate::ValidationError;

/// A success with a value, or a failure with the validation errors that explain it. It never changes once made: every
/// method returns a new result.
#[derive(Debug, Clone, PartialEq, Eq, Hash)]
pub struct ValidatedResult<TResult> {
    is_success: bool,
    value: Option<TResult>,
    validation_results: Vec<ValidationError>,
}

impl<TResult: Clone> ValidatedResult<TResult> {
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

    pub fn validation_results(&self) -> &[ValidationError] {
        &self.validation_results
    }

    pub fn with_validation_results(self, validation_results: Vec<ValidationError>) -> Self {
        Self {
            validation_results,
            ..self
        }
    }

    /// The first error, if any.
    pub fn validation_result(&self) -> Option<&ValidationError> {
        self.validation_results.first()
    }

    /// RESULT:OP-VALUE-OR-THROW
    ///
    /// # Panics
    ///
    /// On a failure, which has no value.
    pub fn value_or_throw(&self) -> TResult {
        match (self.is_success, &self.value) {
            (true, Some(value)) => value.clone(),
            _ => panic!("Cannot get value from a failed result."),
        }
    }

    /// RESULT:OP-SUCCESS-VALIDATED
    pub fn success(value: TResult) -> Self {
        Self {
            is_success: true,
            value: Some(value),
            validation_results: Vec::new(),
        }
    }

    /// RESULT:OP-FAILURE-VALIDATED
    ///
    /// The result keeps its own copy of the error.
    pub fn failure(validation_result: ValidationError) -> Self {
        Self::failures(vec![validation_result])
    }

    /// A failure with several errors, as `combine` makes.
    ///
    /// # Panics
    ///
    /// Without an error: a failure always says why.
    pub(crate) fn failures(validation_results: Vec<ValidationError>) -> Self {
        assert!(
            !validation_results.is_empty(),
            "At least one validation error is required."
        );
        Self {
            is_success: false,
            value: None,
            validation_results,
        }
    }

    /// The value of a success; only a success calls it.
    fn success_value(&self) -> Option<TResult> {
        if self.is_success {
            self.value.clone()
        } else {
            None
        }
    }

    /// RESULT:OP-MATCH
    pub fn r#match<TMatch>(
        &self,
        mut on_success: impl FnMut(TResult) -> TMatch,
        mut on_failure: impl FnMut(Vec<ValidationError>) -> TMatch,
    ) -> TMatch {
        match self.success_value() {
            Some(value) => on_success(value),
            None => on_failure(self.validation_results.clone()),
        }
    }

    /// RESULT:OP-MATCH-ASYNC
    pub async fn match_async<TMatch>(
        &self,
        mut on_success: impl AsyncFnMut(TResult) -> TMatch,
        mut on_failure: impl AsyncFnMut(Vec<ValidationError>) -> TMatch,
    ) -> TMatch {
        match self.success_value() {
            Some(value) => on_success(value).await,
            None => on_failure(self.validation_results.clone()).await,
        }
    }

    /// RESULT:OP-MAP
    pub fn map<TOut: Clone>(
        &self,
        mut mapper: impl FnMut(TResult) -> TOut,
    ) -> ValidatedResult<TOut> {
        match self.success_value() {
            Some(value) => ValidatedResult::success(mapper(value)),
            None => ValidatedResult::failures(self.validation_results.clone()),
        }
    }

    /// RESULT:OP-BIND
    pub fn bind<TOut: Clone>(
        &self,
        mut binder: impl FnMut(TResult) -> ValidatedResult<TOut>,
    ) -> ValidatedResult<TOut> {
        match self.success_value() {
            Some(value) => binder(value),
            None => ValidatedResult::failures(self.validation_results.clone()),
        }
    }

    /// RESULT:OP-THEN
    pub fn then<TOut: Clone>(
        &self,
        binder: impl FnMut(TResult) -> ValidatedResult<TOut>,
    ) -> ValidatedResult<TOut> {
        self.bind(binder)
    }

    /// RESULT:OP-RECOVER
    pub fn recover(&self, mut recovery: impl FnMut(Vec<ValidationError>) -> TResult) -> Self {
        if self.is_failure() && !self.validation_results.is_empty() {
            Self::success(recovery(self.validation_results.clone()))
        } else {
            self.clone()
        }
    }

    /// RESULT:OP-TAP
    pub fn tap(&self, mut action: impl FnMut(TResult)) -> Self {
        if let Some(value) = self.success_value() {
            action(value);
        }
        self.clone()
    }

    /// RESULT:OP-TAP-ERROR
    pub fn tap_error(&self, mut action: impl FnMut(Vec<ValidationError>)) -> Self {
        if self.is_failure() {
            action(self.validation_results.clone());
        }
        self.clone()
    }

    /// RESULT:OP-ENSURE
    pub fn ensure(
        &self,
        mut predicate: impl FnMut(TResult) -> bool,
        mut error_factory: impl FnMut() -> ValidationError,
    ) -> Self {
        match self.success_value() {
            Some(value) if !predicate(value.clone()) => Self::failure(error_factory()),
            _ => self.clone(),
        }
    }

    /// RESULT:OP-ENSURE-FROM-VALUE
    pub fn ensure_from_value(
        &self,
        mut predicate: impl FnMut(TResult) -> bool,
        mut error_factory: impl FnMut(TResult) -> ValidationError,
    ) -> Self {
        match self.success_value() {
            Some(value) if !predicate(value.clone()) => Self::failure(error_factory(value)),
            _ => self.clone(),
        }
    }

    /// RESULT:OP-VALUE-OR-DEFAULT
    pub fn value_or_default(&self, fallback: TResult) -> TResult {
        self.success_value().unwrap_or(fallback)
    }

    /// RESULT:OP-VALUE-OR-ELSE
    pub fn value_or_else(
        &self,
        mut fallback: impl FnMut(Vec<ValidationError>) -> TResult,
    ) -> TResult {
        self.success_value()
            .unwrap_or_else(|| fallback(self.validation_results.clone()))
    }
}

/// The async forms. Each returns a pending result, which owns what it needs until it is awaited.
impl<TResult: Clone + 'static> ValidatedResult<TResult> {
    /// RESULT:OP-MAP-ASYNC
    pub fn map_async<TOut: Clone + 'static>(
        &self,
        mut mapper: impl AsyncFnMut(TResult) -> TOut + 'static,
    ) -> PendingValidatedResult<TOut> {
        let result = self.clone();
        PendingValidatedResult::new(async move {
            match result.success_value() {
                Some(value) => ValidatedResult::success(mapper(value).await),
                None => ValidatedResult::failures(result.validation_results),
            }
        })
    }

    /// RESULT:OP-BIND-ASYNC
    pub fn bind_async<TOut: Clone + 'static>(
        &self,
        mut binder: impl AsyncFnMut(TResult) -> ValidatedResult<TOut> + 'static,
    ) -> PendingValidatedResult<TOut> {
        let result = self.clone();
        PendingValidatedResult::new(async move {
            match result.success_value() {
                Some(value) => binder(value).await,
                None => ValidatedResult::failures(result.validation_results),
            }
        })
    }

    /// RESULT:OP-THEN-ASYNC
    pub fn then_async<TOut: Clone + 'static>(
        &self,
        binder: impl AsyncFnMut(TResult) -> ValidatedResult<TOut> + 'static,
    ) -> PendingValidatedResult<TOut> {
        self.bind_async(binder)
    }

    /// RESULT:OP-RECOVER-ASYNC
    pub fn recover_async(
        &self,
        mut recovery: impl AsyncFnMut(Vec<ValidationError>) -> TResult + 'static,
    ) -> PendingValidatedResult<TResult> {
        let result = self.clone();
        PendingValidatedResult::new(async move {
            if result.is_failure() && !result.validation_results.is_empty() {
                Self::success(recovery(result.validation_results).await)
            } else {
                result
            }
        })
    }

    /// RESULT:OP-TAP-ASYNC
    pub fn tap_async(
        &self,
        mut action: impl AsyncFnMut(TResult) + 'static,
    ) -> PendingValidatedResult<TResult> {
        let result = self.clone();
        PendingValidatedResult::new(async move {
            if let Some(value) = result.success_value() {
                action(value).await;
            }
            result
        })
    }

    /// RESULT:OP-TAP-ERROR-ASYNC
    pub fn tap_error_async(
        &self,
        mut action: impl AsyncFnMut(Vec<ValidationError>) + 'static,
    ) -> PendingValidatedResult<TResult> {
        let result = self.clone();
        PendingValidatedResult::new(async move {
            if result.is_failure() {
                action(result.validation_results.clone()).await;
            }
            result
        })
    }
}

impl<TResult: Clone> IResult for ValidatedResult<TResult> {
    fn is_success(&self) -> bool {
        Self::is_success(self)
    }

    fn is_failure(&self) -> bool {
        Self::is_failure(self)
    }
}
