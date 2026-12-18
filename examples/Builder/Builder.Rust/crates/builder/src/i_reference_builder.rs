use std::future::Future;
use std::pin::Pin;

use result::ValidatedResult;

use crate::CancellationToken;
use crate::IBuilder;
use crate::Reference;
use crate::VisitedObjects;

/// The future of a build. It is boxed, so that builders whose objects refer to each other can build each other.
pub type BuildFuture<'a, TOutput> = Pin<Box<dyn Future<Output = TOutput> + 'a>>;

/// A builder that resolves a reference to the object it builds. Every [`crate::AbstractBuilder`] is one.
pub trait IReferenceBuilder<TClass: Clone>: IBuilder {
    /// Builds the object once, and returns the reference to it. Without visited objects, the build starts a graph of
    /// its own.
    fn build_async<'a>(
        &'a self,
        visited_objects: Option<&'a VisitedObjects>,
        cancellation_token: Option<&'a CancellationToken>,
    ) -> BuildFuture<'a, ValidatedResult<Reference<TClass>>>
    where
        TClass: 'a;

    /// The reference that the build resolves: the same before and after the build.
    fn reference(&self) -> Reference<TClass>;
}
