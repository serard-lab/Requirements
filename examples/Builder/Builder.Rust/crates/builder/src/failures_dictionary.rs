use std::collections::HashMap;

use crate::BuildError;
use crate::MemberName;

/// Errors by member. Its keys hash and compare as `MemberName` does: Rust's maps take no comparer.
#[derive(Debug, Default)]
pub struct FailuresDictionary {
    failures: HashMap<MemberName, Vec<BuildError>>,
}

impl FailuresDictionary {
    pub fn new() -> Self {
        Self::default()
    }

    pub fn with_dictionary(dictionary: HashMap<MemberName, Vec<BuildError>>) -> Self {
        Self {
            failures: dictionary,
        }
    }

    pub fn with_capacity(capacity: usize) -> Self {
        Self {
            failures: HashMap::with_capacity(capacity),
        }
    }
}

impl std::ops::Deref for FailuresDictionary {
    type Target = HashMap<MemberName, Vec<BuildError>>;

    fn deref(&self) -> &Self::Target {
        &self.failures
    }
}

impl std::ops::DerefMut for FailuresDictionary {
    fn deref_mut(&mut self) -> &mut Self::Target {
        &mut self.failures
    }
}
