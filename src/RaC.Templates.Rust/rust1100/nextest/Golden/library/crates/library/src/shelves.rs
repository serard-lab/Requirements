use crate::IStore;

/// LIBRARY:OP-FILL
pub fn fill<T: Clone, TStore: Clone + IStore<T>>(
    store: TStore,
    values: impl IntoIterator<Item = T>,
) -> TStore {
    let _ = store;
    let _ = values;
    todo!("LIBRARY:OP-FILL")
}
