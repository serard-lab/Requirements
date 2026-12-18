use std::marker::PhantomData;

use crate::IReferenceBuilder;
use crate::ReferenceList;

/// A list of builders, which also lists their references.
#[derive(Debug)]
pub struct BuilderList<TClass, TBuilder> {
    builders: Vec<TBuilder>,
    class: PhantomData<fn() -> TClass>,
}

impl<TClass, TBuilder> BuilderList<TClass, TBuilder>
where
    TClass: Clone,
    TBuilder: Default + IReferenceBuilder<TClass>,
{
    pub fn new() -> Self {
        Self {
            builders: Vec::new(),
            class: PhantomData,
        }
    }

    /// BUILDER:OP-BUILDER-LIST-AS-REFERENCE-LIST
    ///
    /// The references of the builders, which their builds resolve.
    pub fn as_reference_list(&self) -> ReferenceList<TClass> {
        ReferenceList::with_references(self.builders.iter().map(IReferenceBuilder::reference))
    }

    /// BUILDER:OP-BUILDER-LIST-NEW
    ///
    /// Adds a new builder, which the body configures.
    pub fn new_with_body(&mut self, body: impl FnOnce(&mut TBuilder)) -> &mut Self {
        let mut builder = TBuilder::default();
        body(&mut builder);
        self.builders.push(builder);
        self
    }
}

impl<TClass, TBuilder> Default for BuilderList<TClass, TBuilder>
where
    TClass: Clone,
    TBuilder: Default + IReferenceBuilder<TClass>,
{
    fn default() -> Self {
        Self::new()
    }
}

impl<TClass, TBuilder> std::ops::Deref for BuilderList<TClass, TBuilder> {
    type Target = Vec<TBuilder>;

    fn deref(&self) -> &Self::Target {
        &self.builders
    }
}

impl<TClass, TBuilder> std::ops::DerefMut for BuilderList<TClass, TBuilder> {
    fn deref_mut(&mut self) -> &mut Self::Target {
        &mut self.builders
    }
}
