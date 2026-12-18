use crate::Reference;

/// A list of references that reads the objects of the resolved ones.
pub trait IReferenceList<TClass: Clone> {
    fn queryable(&self) -> Vec<TClass>;
    fn as_enumerable(&self) -> Vec<TClass>;
    fn element_at(&self, index: usize) -> TClass;
    fn any_matching(&self, value: &mut dyn FnMut(&TClass) -> bool) -> bool;
    fn any(&self) -> bool;
    fn add_reference(&mut self, reference: &Reference<TClass>);
    fn contains_reference(&self, reference: &Reference<TClass>) -> bool;
}
