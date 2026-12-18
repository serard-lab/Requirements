#[derive(Debug, Clone, PartialEq)]
pub struct Result<T, E> {
    // The state goes here, in place of this field.
    _state: std::marker::PhantomData<(T, E)>,
}

impl<T: Clone, E: Clone> Result<T, E> {
    pub fn is_ok(&self) -> bool {
        todo!()
    }

    pub fn value(&self) -> &T {
        todo!()
    }

    pub fn error(&self) -> &E {
        todo!()
    }

    pub fn ok(value: T) -> Self {
        let _ = value;
        todo!()
    }

    pub fn err(error: E) -> Self {
        let _ = error;
        todo!()
    }

    /// RESULT:OP-MAP
    pub fn map<U: Clone>(&self, transform: impl FnMut(T) -> U) -> Result<U, E> {
        let _ = transform;
        todo!("RESULT:OP-MAP")
    }
}
