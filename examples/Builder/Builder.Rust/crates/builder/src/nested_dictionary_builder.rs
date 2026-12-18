use std::collections::HashMap;
use std::hash::Hash;
use std::sync::Arc;

use crate::AbstractBuilder;
use crate::CancellationToken;
use crate::IReferenceBuilder;
use crate::VisitedObjects;

/// A dictionary whose values are given, or built by builders. The last entry of a key wins, whatever its kind. A
/// builder may be shared, as C#'s objects are: it builds once.
pub struct NestedDictionaryBuilder<TKey, TValue, TValueBuilder> {
    values: HashMap<TKey, TValue>,
    builders: HashMap<TKey, Arc<TValueBuilder>>,
}

impl<TKey, TValue, TValueBuilder> NestedDictionaryBuilder<TKey, TValue, TValueBuilder>
where
    TKey: Clone + Eq + Hash,
    TValue: Clone,
    TValueBuilder: Default + AbstractBuilder<Class = TValue>,
{
    pub fn new() -> Self {
        Self {
            values: HashMap::new(),
            builders: HashMap::new(),
        }
    }

    /// BUILDER:OP-NESTED-DICTIONARY-WITH
    pub fn with(&mut self, key: TKey, value: TValue) -> &mut Self {
        self.builders.remove(&key);
        self.values.insert(key, value);
        self
    }

    /// BUILDER:OP-NESTED-DICTIONARY-WITH-CONFIGURED
    ///
    /// Builds the value with a new builder, which the function configures.
    pub fn with_configured(
        &mut self,
        key: TKey,
        configure: impl FnOnce(&mut TValueBuilder) -> &mut TValueBuilder,
    ) -> &mut Self {
        let mut builder = TValueBuilder::default();
        configure(&mut builder);
        self.with_builder(key, builder)
    }

    /// BUILDER:OP-NESTED-DICTIONARY-WITH-BUILDER
    ///
    /// Builds the value with the builder: an `Arc` of it shares it.
    pub fn with_builder(&mut self, key: TKey, builder: impl Into<Arc<TValueBuilder>>) -> &mut Self {
        self.values.remove(&key);
        self.builders.insert(key, builder.into());
        self
    }

    /// BUILDER:OP-NESTED-DICTIONARY-BUILD
    ///
    /// The given values and the built ones. The builders build in the graph of the visited objects.
    ///
    /// # Panics
    ///
    /// When a build fails, as C# throws: "Cannot get value from a failed result.". When a builder was visited before
    /// and is not built yet, with a [`crate::ReferenceNotResolvedException`].
    pub async fn build_async(
        &self,
        visited_objects: &VisitedObjects,
        cancellation_token: Option<&CancellationToken>,
    ) -> HashMap<TKey, TValue> {
        let mut built = self.values.clone();
        for (key, builder) in &self.builders {
            let reference = builder
                .build_async(Some(visited_objects), cancellation_token)
                .await
                .value_or_throw();
            built.insert(key.clone(), reference.resolved());
        }
        built
    }
}

impl<TKey, TValue, TValueBuilder> Default for NestedDictionaryBuilder<TKey, TValue, TValueBuilder>
where
    TKey: Clone + Eq + Hash,
    TValue: Clone,
    TValueBuilder: Default + AbstractBuilder<Class = TValue>,
{
    fn default() -> Self {
        Self::new()
    }
}
