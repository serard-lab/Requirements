use crate::IReferenceList;
use crate::Reference;

/// A list of references, which reads the objects of the resolved ones. Its indexes count the unresolved references
/// too. Items compare with `==`: a type whose instances have an identity, as C#'s classes do, compares them so.
#[derive(Debug, Clone)]
pub struct ReferenceList<TClass> {
    references: Vec<Reference<TClass>>,
}

impl<TClass: Clone> ReferenceList<TClass> {
    pub fn new() -> Self {
        Self {
            references: Vec::new(),
        }
    }

    /// A list of the given references, which it shares: their resolution shows in the list.
    pub fn with_references(references: impl IntoIterator<Item = Reference<TClass>>) -> Self {
        Self {
            references: references.into_iter().collect(),
        }
    }

    /// The resolved objects, as C#'s `IQueryable` of them.
    pub fn queryable(&self) -> Vec<TClass> {
        self.as_enumerable()
    }

    /// The number of references, resolved or not.
    pub fn count(&self) -> usize {
        self.references.len()
    }

    pub fn is_read_only(&self) -> bool {
        false
    }

    /// BUILDER:OP-REFERENCE-LIST-AS-ENUMERABLE
    ///
    /// The objects of the resolved references, in order.
    pub fn as_enumerable(&self) -> Vec<TClass> {
        self.references
            .iter()
            .filter_map(Reference::try_resolved)
            .collect()
    }

    /// BUILDER:OP-REFERENCE-LIST-ADD-REFERENCE
    pub fn add_reference(&mut self, reference: &Reference<TClass>) {
        self.references.push(reference.clone());
    }

    /// BUILDER:OP-REFERENCE-LIST-ADD
    ///
    /// Adds a resolved reference to the object.
    pub fn add(&mut self, instance: TClass) {
        self.references.push(Reference::resolved_to(instance));
    }

    /// BUILDER:OP-REFERENCE-LIST-CONTAINS-REFERENCE
    ///
    /// Whether the list holds this reference: another reference to the same object does not count.
    pub fn contains_reference(&self, reference: &Reference<TClass>) -> bool {
        self.references.contains(reference)
    }

    /// BUILDER:OP-REFERENCE-LIST-ELEMENT-AT
    ///
    /// # Panics
    ///
    /// When the reference at the index is unresolved, with a [`crate::ReferenceNotResolvedException`].
    pub fn element_at(&self, index: usize) -> TClass {
        self.references[index].resolved()
    }

    /// The object at the index, as C#'s indexer.
    ///
    /// # Panics
    ///
    /// When the reference at the index is unresolved, with a [`crate::ReferenceNotResolvedException`].
    pub fn get(&self, index: usize) -> TClass {
        self.element_at(index)
    }

    /// Puts a resolved reference to the object at the index, as C#'s indexer.
    pub fn set(&mut self, index: usize, item: TClass) {
        self.references[index] = Reference::resolved_to(item);
    }

    /// BUILDER:OP-REFERENCE-LIST-ANY-MATCHING
    pub fn any_matching(&self, mut value: impl FnMut(&TClass) -> bool) -> bool {
        self.resolved().any(|item| value(&item))
    }

    /// BUILDER:OP-REFERENCE-LIST-ANY
    ///
    /// Whether a reference is resolved.
    pub fn any(&self) -> bool {
        self.references.iter().any(Reference::is_resolved)
    }

    /// BUILDER:OP-REFERENCE-LIST-ALL
    ///
    /// Whether every reference is resolved to an object that matches: an unresolved reference fails.
    pub fn all(&self, mut value: impl FnMut(&TClass) -> bool) -> bool {
        self.references
            .iter()
            .all(|reference| reference.try_resolved().is_some_and(|item| value(&item)))
    }

    /// BUILDER:OP-REFERENCE-LIST-WHERE
    pub fn r#where(&self, mut predicate: impl FnMut(&TClass) -> bool) -> Vec<TClass> {
        self.resolved().filter(|item| predicate(item)).collect()
    }

    /// BUILDER:OP-REFERENCE-LIST-SELECT
    pub fn select<TOtherClass>(
        &self,
        mut mapper: impl FnMut(&TClass) -> TOtherClass,
    ) -> Vec<TOtherClass> {
        self.resolved().map(|item| mapper(&item)).collect()
    }

    /// BUILDER:OP-REFERENCE-LIST-INSERT
    ///
    /// Inserts a resolved reference to the object.
    pub fn insert(&mut self, index: usize, item: TClass) {
        self.references.insert(index, Reference::resolved_to(item));
    }

    /// BUILDER:OP-REFERENCE-LIST-REMOVE-AT
    pub fn remove_at(&mut self, index: usize) {
        self.references.remove(index);
    }

    /// BUILDER:OP-REFERENCE-LIST-CLEAR
    pub fn clear(&mut self) {
        self.references.clear();
    }

    /// BUILDER:OP-REFERENCE-LIST-COPY-TO
    ///
    /// Copies the resolved objects into the array, from the index on.
    pub fn copy_to(&self, array: &mut [Option<TClass>], array_index: usize) {
        for (slot, item) in array[array_index..].iter_mut().zip(self.resolved()) {
            *slot = Some(item);
        }
    }

    /// BUILDER:OP-REFERENCE-LIST-GET-ENUMERATOR
    pub fn get_enumerator(&self) -> std::vec::IntoIter<TClass> {
        self.as_enumerable().into_iter()
    }

    fn resolved(&self) -> impl Iterator<Item = TClass> + '_ {
        self.references.iter().filter_map(Reference::try_resolved)
    }
}

impl<TClass: Clone + PartialEq> ReferenceList<TClass> {
    /// BUILDER:OP-REFERENCE-LIST-CONTAINS
    pub fn contains(&self, instance: &TClass) -> bool {
        self.resolved().any(|item| item == *instance)
    }

    /// BUILDER:OP-REFERENCE-LIST-INDEX-OF
    ///
    /// # Panics
    ///
    /// When no resolved reference is to the item, with the message "Item not found", as C#'s
    /// `InvalidOperationException`.
    pub fn index_of(&self, item: &TClass) -> usize {
        self.references
            .iter()
            .position(|reference| reference.try_resolved().as_ref() == Some(item))
            .expect("Item not found")
    }

    /// BUILDER:OP-REFERENCE-LIST-REMOVE
    ///
    /// Removes the first reference to the item, and tells whether there was one.
    pub fn remove(&mut self, item: &TClass) -> bool {
        let found = self
            .references
            .iter()
            .position(|reference| reference.try_resolved().as_ref() == Some(item));
        if let Some(index) = found {
            self.references.remove(index);
        }
        found.is_some()
    }
}

impl<TClass: Clone> Default for ReferenceList<TClass> {
    fn default() -> Self {
        Self::new()
    }
}

impl<TClass: Clone> IntoIterator for &ReferenceList<TClass> {
    type Item = TClass;
    type IntoIter = std::vec::IntoIter<TClass>;

    /// The objects of the resolved references.
    fn into_iter(self) -> Self::IntoIter {
        self.get_enumerator()
    }
}

impl<TClass: Clone> IReferenceList<TClass> for ReferenceList<TClass> {
    fn queryable(&self) -> Vec<TClass> {
        Self::queryable(self)
    }

    fn as_enumerable(&self) -> Vec<TClass> {
        Self::as_enumerable(self)
    }

    fn element_at(&self, index: usize) -> TClass {
        Self::element_at(self, index)
    }

    fn any_matching(&self, value: &mut dyn FnMut(&TClass) -> bool) -> bool {
        Self::any_matching(self, value)
    }

    fn any(&self) -> bool {
        Self::any(self)
    }

    fn add_reference(&mut self, reference: &Reference<TClass>) {
        Self::add_reference(self, reference);
    }

    fn contains_reference(&self, reference: &Reference<TClass>) -> bool {
        Self::contains_reference(self, reference)
    }
}
