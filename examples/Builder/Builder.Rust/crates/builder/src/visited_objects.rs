use std::collections::HashSet;
use std::sync::Mutex;

use crate::BuilderId;
use crate::IBuilder;

/// The objects that a build of a graph has met, so that it builds each once and stops at cycles. Objects count by
/// identity: two equal objects are two objects.
#[derive(Debug, Default)]
pub struct VisitedObjects {
    visited: Mutex<HashSet<Key>>,
}

/// An object by its address, or a builder by its identity, which outlives the builder: the address of a builder that
/// is gone may come back with another builder.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
enum Key {
    Address(usize),
    Builder(BuilderId),
}

impl VisitedObjects {
    pub fn new() -> Self {
        Self::default()
    }

    /// BUILDER:OP-IS-VISITED
    ///
    /// Whether the object was met before; the first call with an object records it and returns false. Nothing is
    /// never visited. The builder itself counts by its identity, as its builds do; another object counts by its
    /// address, so it must live as long as the visited objects are used.
    pub fn is_visited<TObject: ?Sized>(
        &self,
        obj: Option<&TObject>,
        builder: &dyn IBuilder,
    ) -> bool {
        let Some(obj) = obj else {
            return false;
        };
        let address = std::ptr::from_ref(obj).cast::<()>().addr();
        if address == std::ptr::from_ref(builder).cast::<()>().addr() {
            self.visit(Key::Builder(builder.builder_id()))
        } else {
            self.visit(Key::Address(address))
        }
    }

    /// Whether the builder was met before, as [`VisitedObjects::is_visited`] with the builder itself.
    pub(crate) fn is_builder_visited(&self, builder: BuilderId) -> bool {
        self.visit(Key::Builder(builder))
    }

    fn visit(&self, key: Key) -> bool {
        !self
            .visited
            .lock()
            .unwrap_or_else(std::sync::PoisonError::into_inner)
            .insert(key)
    }
}
