#[derive(Debug)]
pub struct AbstractStoreState<T> {
    // The state goes here, in place of this field.
    _state: std::marker::PhantomData<T>,
}

impl<T: Clone> AbstractStoreState<T> {
    pub fn new() -> Self {
        todo!()
    }

    pub fn describe(value: Option<&dyn std::any::Any>) -> String {
        let _ = value;
        todo!()
    }
}

impl<T: Clone> Default for AbstractStoreState<T> {
    fn default() -> Self {
        Self::new()
    }
}
