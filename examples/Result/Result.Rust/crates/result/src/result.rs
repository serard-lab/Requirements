use std::any::Any;
use std::future::Future;
use std::panic::{self, AssertUnwindSafe};
use std::pin::Pin;
use std::task::{Context, Poll};

use crate::IResult;
use crate::TypedResult;
use crate::ValidatedResult;

/// A success or a failure without a value. It also gathers the functions that make results of the other kinds.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub struct Result {
    is_success: bool,
}

/// Writes `combine2` to `combine7`: a success with the tuple of the values when every result succeeds, otherwise a
/// failure with the errors of every failed result, in order.
macro_rules! combine {
    ($(#[$doc:meta])* $name:ident: $($result:ident: $type:ident),+) => {
        $(#[$doc])*
        pub fn $name<$($type: Clone),+>($($result: &ValidatedResult<$type>),+) -> ValidatedResult<($($type,)+)> {
            if $($result.is_success())&&+ {
                ValidatedResult::success(($($result.value().cloned().expect("a success has a value"),)+))
            } else {
                ValidatedResult::failures([$($result.validation_results()),+].concat())
            }
        }
    };
}

impl Result {
    pub fn is_success(&self) -> bool {
        self.is_success
    }

    pub fn with_is_success(self, is_success: bool) -> Self {
        Self { is_success }
    }

    pub fn is_failure(&self) -> bool {
        !self.is_success
    }

    /// RESULT:OP-SUCCESS
    pub fn success() -> Self {
        Self { is_success: true }
    }

    /// RESULT:OP-FAILURE
    pub fn failure() -> Self {
        Self { is_success: false }
    }

    /// RESULT:OP-MATCH-PLAIN
    pub fn r#match<TMatch>(
        &self,
        mut on_success: impl FnMut() -> TMatch,
        mut on_failure: impl FnMut() -> TMatch,
    ) -> TMatch {
        if self.is_success {
            on_success()
        } else {
            on_failure()
        }
    }

    /// RESULT:OP-MATCH-ASYNC-PLAIN
    pub async fn match_async<TMatch>(
        &self,
        mut on_success: impl AsyncFnMut() -> TMatch,
        mut on_failure: impl AsyncFnMut() -> TMatch,
    ) -> TMatch {
        if self.is_success {
            on_success().await
        } else {
            on_failure().await
        }
    }

    combine!(
        /// RESULT:OP-COMBINE-2
        combine2: r1: T1, r2: T2
    );
    combine!(
        /// RESULT:OP-COMBINE-3
        combine3: r1: T1, r2: T2, r3: T3
    );
    combine!(
        /// RESULT:OP-COMBINE-4
        combine4: r1: T1, r2: T2, r3: T3, r4: T4
    );
    combine!(
        /// RESULT:OP-COMBINE-5
        combine5: r1: T1, r2: T2, r3: T3, r4: T4, r5: T5
    );
    combine!(
        /// RESULT:OP-COMBINE-6
        combine6: r1: T1, r2: T2, r3: T3, r4: T4, r5: T5, r6: T6
    );
    combine!(
        /// RESULT:OP-COMBINE-7
        combine7: r1: T1, r2: T2, r3: T3, r4: T4, r5: T5, r6: T6, r7: T7
    );

    /// RESULT:OP-FROM-TRY
    ///
    /// Rust has no exceptions: a factory throws by panicking with the error as payload, as
    /// `std::panic::panic_any(error)` does. A panic with a payload of type `TError` becomes a failure; any other panic
    /// goes on to the caller unchanged.
    pub fn from_try<TResult: Clone, TError: Clone + std::error::Error + 'static>(
        factory: impl FnOnce() -> TResult,
    ) -> TypedResult<TResult, TError> {
        match panic::catch_unwind(AssertUnwindSafe(factory)) {
            Ok(value) => TypedResult::success(value),
            Err(payload) => TypedResult::failure(expected(payload)),
        }
    }

    /// RESULT:OP-FROM-TRY-ASYNC
    ///
    /// As [`Result::from_try`], for a panic while the factory's future runs.
    pub async fn from_try_async<TResult: Clone, TError: Clone + std::error::Error + 'static>(
        factory: impl AsyncFnOnce() -> TResult,
    ) -> TypedResult<TResult, TError> {
        let future = panic::catch_unwind(AssertUnwindSafe(|| factory()));
        let outcome = match future {
            Ok(future) => CatchUnwind(Box::pin(future)).await,
            Err(payload) => Err(payload),
        };
        match outcome {
            Ok(value) => TypedResult::success(value),
            Err(payload) => TypedResult::failure(expected(payload)),
        }
    }
}

impl IResult for Result {
    fn is_success(&self) -> bool {
        Self::is_success(self)
    }

    fn is_failure(&self) -> bool {
        Self::is_failure(self)
    }
}

/// The error of a panic whose payload is a `TError`. Any other panic goes on.
fn expected<TError: 'static>(payload: Box<dyn Any + Send>) -> TError {
    match payload.downcast::<TError>() {
        Ok(error) => *error,
        Err(other) => panic::resume_unwind(other),
    }
}

/// Polls a future and catches a panic of any poll.
struct CatchUnwind<F>(Pin<Box<F>>);

impl<F: Future> Future for CatchUnwind<F> {
    type Output = std::result::Result<F::Output, Box<dyn Any + Send>>;

    fn poll(mut self: Pin<&mut Self>, context: &mut Context<'_>) -> Poll<Self::Output> {
        let inner = self.0.as_mut();
        match panic::catch_unwind(AssertUnwindSafe(|| inner.poll(context))) {
            Ok(Poll::Pending) => Poll::Pending,
            Ok(Poll::Ready(value)) => Poll::Ready(Ok(value)),
            Err(payload) => Poll::Ready(Err(payload)),
        }
    }
}
