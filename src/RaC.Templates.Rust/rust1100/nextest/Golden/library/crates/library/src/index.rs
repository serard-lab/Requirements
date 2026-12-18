#[derive(Debug)]
pub struct Index<TKey> {
    // The state goes here, in place of this field.
    _state: std::marker::PhantomData<TKey>,
}

impl<TKey: Clone> Index<TKey> {
    pub fn new() -> Self {
        todo!()
    }

    pub fn with_comparer(comparer: impl Fn(&TKey, &TKey) -> bool) -> Self {
        let _ = comparer;
        todo!()
    }
}

impl<TKey: Clone> Default for Index<TKey> {
    fn default() -> Self {
        Self::new()
    }
}

impl<TKey: Clone> std::ops::Deref for Index<TKey> {
    type Target = std::collections::HashMap<TKey, Vec<String>>;

    fn deref(&self) -> &Self::Target {
        todo!()
    }
}

impl<TKey: Clone> std::ops::DerefMut for Index<TKey> {
    fn deref_mut(&mut self) -> &mut Self::Target {
        todo!()
    }
}
