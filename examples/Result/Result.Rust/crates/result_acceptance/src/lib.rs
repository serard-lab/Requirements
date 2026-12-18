//! What the acceptance tests share, as the samples of the specification. The tests are in tests/acceptance, one module
//! per criterion.

use std::fmt::{Debug, Display};
use std::future::{Future, IntoFuture};
use std::hash::Hash;
use std::pin::pin;
use std::task::{Context, Poll, Waker};

use result::ValidationError;

/// A type that the generic checks run with. The specification names two: integers and text.
pub trait Sample: Clone + Debug + Display + PartialEq + Eq + Hash + Send + Sync + 'static {
    /// 42 gives 42, or "value-42".
    fn of(number: i32) -> Self;
}

impl Sample for i32 {
    fn of(number: i32) -> Self {
        number
    }
}

impl Sample for String {
    fn of(number: i32) -> Self {
        format!("value-{number}")
    }
}

/// The sample of 42.
pub fn sample<T: Sample>() -> T {
    T::of(42)
}

/// A validation error: "error-1" about Member1.
pub fn error(number: i32) -> ValidationError {
    ValidationError::new(format!("error-{number}"), [format!("Member{number}")])
}

/// The length of a value's text, which the specification's mappers use: `x.ToString().Length`.
pub fn length(value: &impl Display) -> i32 {
    i32::try_from(value.to_string().len()).expect("a short text")
}

/// A number of items, such as a number of errors, as the specification's `Count`.
pub fn count(items: usize) -> i32 {
    i32::try_from(items).expect("a small number")
}

/// The message of the panic that an action raises, or None when it does not panic.
pub fn panic_message(action: impl FnOnce()) -> Option<String> {
    let payload = std::panic::catch_unwind(std::panic::AssertUnwindSafe(action)).err()?;
    payload.downcast_ref::<String>().cloned().or_else(|| {
        payload
            .downcast_ref::<&str>()
            .map(|message| (*message).to_string())
    })
}

/// What a side effect saw: a value, or an error (the number of errors, for a validated result).
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Seen<T, E> {
    Value(T),
    Error(E),
}

/// Runs a future to its end on this thread, as the specification's `Samples.Wait` does with a task.
pub fn wait<F: IntoFuture>(future: F) -> F::Output {
    let mut future = pin!(future.into_future());
    let mut context = Context::from_waker(Waker::noop());
    loop {
        if let Poll::Ready(output) = future.as_mut().poll(&mut context) {
            return output;
        }
        std::thread::yield_now();
    }
}

/// A future that is not ready the first time it is polled, as C#'s `Task.Yield`.
pub fn yield_once() -> impl Future<Output = ()> {
    let mut yielded = false;
    std::future::poll_fn(move |context| {
        if yielded {
            Poll::Ready(())
        } else {
            yielded = true;
            context.waker().wake_by_ref();
            Poll::Pending
        }
    })
}

/// The error that `Result::from_try` expects in the checks, as C#'s `InvalidOperationException`. Rust has no subclasses,
/// so the kinds of the error stand for them: `ObjectDisposed` is an invalid operation too.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum InvalidOperation {
    Plain(String),
    ObjectDisposed(String),
}

impl Display for InvalidOperation {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::Plain(message) => write!(formatter, "invalid operation: {message}"),
            Self::ObjectDisposed(message) => write!(formatter, "object disposed: {message}"),
        }
    }
}

impl std::error::Error for InvalidOperation {}

/// Another error, which `Result::from_try` lets through, as C#'s `ArgumentException`.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct InvalidArgument(pub String);

/// Fails the test with the criterion's reason unless the condition holds, as the specification's `Expect`.
#[macro_export]
macro_rules! expect {
    ($criterion:ty, $condition:expr) => {
        assert!($condition, "{}", <$criterion>::FAILURE)
    };
}

/// Calls a generic check with every combination of the sample types: one `_` per type parameter.
#[macro_export]
macro_rules! with_every_sample {
    ($check:ident [] $($types:ty,)*) => {
        $check::<$($types),*>();
    };
    ($check:ident [_ $($rest:tt)*] $($types:ty,)*) => {
        $crate::with_every_sample!($check [$($rest)*] $($types,)* i32,);
        $crate::with_every_sample!($check [$($rest)*] $($types,)* String,);
    };
}
