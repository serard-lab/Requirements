pub trait ITypedStore<T: Clone, TError: Clone + std::error::Error> {
    fn typed_key(&mut self) -> (String, i32);
}
