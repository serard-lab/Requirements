use std::sync::atomic::{AtomicU64, Ordering};

use result::ValidatedResult;
use result::ValidationError;

use crate::Reference;
use crate::ValidationResult;

/// The identity of a builder, which no other builder of the process has. Visited objects record builders by it: an
/// address may come back with another builder once the first is gone.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub struct BuilderId(u64);

impl BuilderId {
    fn next() -> Self {
        static NEXT: AtomicU64 = AtomicU64::new(0);
        Self(NEXT.fetch_add(1, Ordering::Relaxed))
    }
}

/// What every [`crate::AbstractBuilder`] holds: its identity, the reference that its build resolves, and the lock that
/// lets one build run at a time. A builder makes one with `AbstractBuilderState::new()` and returns it from
/// `abstract_builder_state`.
#[derive(Debug)]
pub struct AbstractBuilderState<TClass> {
    id: BuilderId,
    reference: Reference<TClass>,
    build_lock: tokio::sync::Mutex<()>,
}

impl<TClass: Clone> AbstractBuilderState<TClass> {
    pub fn new() -> Self {
        Self {
            id: BuilderId::next(),
            reference: Reference::new(),
            build_lock: tokio::sync::Mutex::new(()),
        }
    }

    /// Whether a validation failed, or succeeded with errors.
    pub fn has_validation_errors(validation_result: &ValidatedResult<ValidationResult>) -> bool {
        !validation_result.is_success() || !validation_result.value_or_throw().is_success()
    }

    /// The error of a failed validation: its own, or the errors that it collected.
    pub fn to_failure_validation_result(
        validation_result: &ValidatedResult<ValidationResult>,
    ) -> ValidationError {
        match validation_result.validation_result() {
            Some(error) if validation_result.is_failure() => error.clone(),
            _ => validation_result.value_or_throw().to_validation_error(),
        }
    }

    pub fn id(&self) -> BuilderId {
        self.id
    }

    pub fn reference(&self) -> &Reference<TClass> {
        &self.reference
    }

    pub(crate) fn build_lock(&self) -> &tokio::sync::Mutex<()> {
        &self.build_lock
    }
}

impl<TClass: Clone> Default for AbstractBuilderState<TClass> {
    fn default() -> Self {
        Self::new()
    }
}
