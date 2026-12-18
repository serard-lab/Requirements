use std::sync::Arc;

use crate::AbstractBuilder;
use crate::CancellationToken;
use crate::IReferenceBuilder;
use crate::VisitedObjects;

/// A list whose items are given, or built by builders. The given items come first. A builder may be shared, as C#'s
/// objects are: it builds once.
pub struct ListBuilder<T, TBuilder> {
    values: Vec<T>,
    builders: Vec<Arc<TBuilder>>,
}

impl<T: Clone, TBuilder: Default + AbstractBuilder<Class = T>> ListBuilder<T, TBuilder> {
    pub fn new() -> Self {
        Self {
            values: Vec::new(),
            builders: Vec::new(),
        }
    }

    /// BUILDER:OP-LIST-BUILDER-ADD
    pub fn add(&mut self, value: T) -> &mut Self {
        self.values.push(value);
        self
    }

    /// BUILDER:OP-LIST-BUILDER-ADD-CONFIGURED
    ///
    /// Builds an item with a new builder, which the function configures.
    pub fn add_configured(&mut self, configure: impl FnOnce(&mut TBuilder)) -> &mut Self {
        let mut builder = TBuilder::default();
        configure(&mut builder);
        self.add_builder(builder)
    }

    /// BUILDER:OP-LIST-BUILDER-ADD-BUILDER
    ///
    /// Builds an item with the builder: an `Arc` of it shares it.
    pub fn add_builder(&mut self, builder: impl Into<Arc<TBuilder>>) -> &mut Self {
        self.builders.push(builder.into());
        self
    }

    /// BUILDER:OP-LIST-BUILDER-BUILD
    ///
    /// The given items, then the built ones. The builders build in the graph of the visited objects.
    ///
    /// # Panics
    ///
    /// When a build fails, as C# throws: "Cannot get value from a failed result.". When a builder was visited before
    /// and is not built yet, with a [`crate::ReferenceNotResolvedException`].
    pub async fn build_async(
        &self,
        visited_objects: &VisitedObjects,
        cancellation_token: Option<&CancellationToken>,
    ) -> Vec<T> {
        let mut built = self.values.clone();
        for builder in &self.builders {
            let reference = builder
                .build_async(Some(visited_objects), cancellation_token)
                .await
                .value_or_throw();
            built.push(reference.resolved());
        }
        built
    }
}

impl<T: Clone, TBuilder: Default + AbstractBuilder<Class = T>> Default
    for ListBuilder<T, TBuilder>
{
    fn default() -> Self {
        Self::new()
    }
}
