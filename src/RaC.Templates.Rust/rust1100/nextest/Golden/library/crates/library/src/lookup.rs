use crate::AbstractStore;

#[derive(Debug)]
pub struct Lookup<TKey, TValue, TMaker> {
    // The state goes here, in place of this field.
    _state: std::marker::PhantomData<(TKey, TValue, TMaker)>,
}

impl<TKey, TValue, TMaker> Lookup<TKey, TValue, TMaker>
where
    TKey: Clone,
    TValue: Clone,
    TMaker: Clone + Default + AbstractStore<TValue>,
{
    pub fn new() -> Self {
        todo!()
    }

    pub fn make(&mut self, key: TKey) -> TMaker {
        let _ = key;
        todo!()
    }
}

impl<TKey, TValue, TMaker> Default for Lookup<TKey, TValue, TMaker>
where
    TKey: Clone,
    TValue: Clone,
    TMaker: Clone + Default + AbstractStore<TValue>,
{
    fn default() -> Self {
        Self::new()
    }
}
