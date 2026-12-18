use std::error::Error;
use std::sync::{Arc, Mutex, MutexGuard};

use result::ValidationError;

use crate::MemberName;

/// An error that a validation collects: any error that can cross threads. A message, a `String` or any such error
/// converts into one.
pub type BuildError = Box<dyn Error + Send + Sync>;

/// An error as the validation keeps it, shared by its clones.
type SharedError = Arc<dyn Error + Send + Sync>;

/// The errors of each member, in the order of the members' first errors.
type Errors = Vec<(MemberName, Vec<SharedError>)>;

/// The errors of a validation, by member. Threads may add errors at the same time. It is a handle, as a C# object is:
/// its clones share the errors.
#[derive(Debug, Clone, Default)]
pub struct ValidationResult {
    errors: Arc<Mutex<Errors>>,
}

impl ValidationResult {
    pub fn new() -> Self {
        Self::default()
    }

    /// True while no member has errors.
    pub fn is_success(&self) -> bool {
        self.lock().is_empty()
    }

    /// BUILDER:OP-ADD-ERROR
    ///
    /// Adds an error about a member, after the member's other errors. Rust has no null: an error is always given.
    pub fn add_error(&self, member_name: &MemberName, exception: impl Into<BuildError>) {
        self.add_errors(member_name, [exception]);
    }

    /// BUILDER:OP-ADD-ERRORS
    ///
    /// Adds errors about a member, in their order. The member counts as failed even when no error is given.
    pub fn add_errors<TError: Into<BuildError>>(
        &self,
        member_name: &MemberName,
        exceptions: impl IntoIterator<Item = TError>,
    ) {
        let mut errors = self.lock();
        let index = match errors.iter().position(|(member, _)| member == member_name) {
            Some(index) => index,
            None => {
                errors.push((member_name.clone(), Vec::new()));
                errors.len() - 1
            }
        };
        errors[index].1.extend(
            exceptions
                .into_iter()
                .map(|error| SharedError::from(error.into())),
        );
    }

    /// BUILDER:OP-ADD-ERROR-PAIRS
    ///
    /// Adds errors, each about its member.
    pub fn add_error_pairs<TError: Into<BuildError>>(
        &self,
        errors: impl IntoIterator<Item = (MemberName, TError)>,
    ) {
        for (member_name, exception) in errors {
            self.add_error(&member_name, exception);
        }
    }

    /// BUILDER:OP-TO-VALIDATION-ERROR
    ///
    /// One validation error: the messages joined with "; ", about the full names of the members. "Validation failed."
    /// stands for a validation without messages.
    pub fn to_validation_error(&self) -> ValidationError {
        const FAILED: &str = "Validation failed.";
        let errors = self.lock();
        let members: Vec<String> = errors
            .iter()
            .map(|(member, _)| member.to_string())
            .collect();
        let messages: Vec<String> = errors
            .iter()
            .flat_map(|(_, exceptions)| exceptions.iter().map(ToString::to_string))
            .collect();
        let message = if messages.is_empty() {
            FAILED.to_string()
        } else {
            messages.join("; ")
        };
        ValidationError::new(message, members)
    }

    fn lock(&self) -> MutexGuard<'_, Errors> {
        self.errors
            .lock()
            .unwrap_or_else(std::sync::PoisonError::into_inner)
    }
}
