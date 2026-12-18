use std::sync::{Arc, Mutex, MutexGuard};

use crate::ReferenceNotResolvedException;

/// An object that may not exist yet: a builder hands its reference out before it builds the object, and resolves it
/// once. A reference is a handle: its clones share one state, and two references are equal when they are the same
/// handle, as C#'s references are.
#[derive(Debug)]
pub struct Reference<TClass> {
    referenced: Arc<Mutex<Option<TClass>>>,
}

impl<TClass: Clone> Reference<TClass> {
    /// A reference to nothing yet.
    pub fn new() -> Self {
        Self {
            referenced: Arc::new(Mutex::new(None)),
        }
    }

    /// A reference that is already resolved to an object.
    pub fn with_reference(reference: TClass) -> Self {
        Self {
            referenced: Arc::new(Mutex::new(Some(reference))),
        }
    }

    pub fn is_resolved(&self) -> bool {
        self.lock().is_some()
    }

    /// BUILDER:OP-REFERENCE-UNRESOLVED
    pub fn unresolved() -> Self {
        Self::new()
    }

    /// BUILDER:OP-REFERENCE-RESOLVED-TO
    pub fn resolved_to(reference: TClass) -> Self {
        Self::with_reference(reference)
    }

    /// BUILDER:OP-RESOLVE
    ///
    /// Resolves the reference and returns it.
    ///
    /// # Panics
    ///
    /// When the reference is already resolved, with the message "Reference already resolved.", as C#'s
    /// `InvalidOperationException`. Rust has no null, so the object is always given.
    pub fn resolve(&self, referenced: TClass) -> Self {
        let mut current = self.lock();
        if current.is_some() {
            // Released first, so that the panic leaves the lock as it was.
            drop(current);
            panic!("Reference already resolved.");
        }
        *current = Some(referenced);
        drop(current);
        self.clone()
    }

    /// The object, or None while the reference is unresolved.
    pub fn try_resolved(&self) -> Option<TClass> {
        self.lock().clone()
    }

    /// BUILDER:OP-RESOLVED
    ///
    /// # Panics
    ///
    /// While the reference is unresolved, with a [`ReferenceNotResolvedException`].
    pub fn resolved(&self) -> TClass {
        self.try_resolved().unwrap_or_else(|| {
            std::panic::panic_any(ReferenceNotResolvedException::new(
                "Reference not resolved.".to_string(),
            ))
        })
    }

    fn lock(&self) -> MutexGuard<'_, Option<TClass>> {
        // A panic while the lock is held cannot leave the option half written.
        self.referenced
            .lock()
            .unwrap_or_else(std::sync::PoisonError::into_inner)
    }
}

impl<TClass> Clone for Reference<TClass> {
    /// The same reference: the clone shares its state.
    fn clone(&self) -> Self {
        Self {
            referenced: Arc::clone(&self.referenced),
        }
    }
}

impl<TClass> PartialEq for Reference<TClass> {
    /// Whether both are the same reference, as C#'s `ReferenceEquals`.
    fn eq(&self, other: &Self) -> bool {
        Arc::ptr_eq(&self.referenced, &other.referenced)
    }
}

impl<TClass> Eq for Reference<TClass> {}

impl<TClass: Clone> Default for Reference<TClass> {
    fn default() -> Self {
        Self::new()
    }
}
