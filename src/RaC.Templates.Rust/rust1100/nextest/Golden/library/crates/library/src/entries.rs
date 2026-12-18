#[derive(Debug)]
pub struct Entries<T> {
    // The state goes here, in place of this field.
    _state: std::marker::PhantomData<T>,
}

impl<T: Clone> Entries<T> {
    pub fn new() -> Self {
        todo!()
    }

    pub fn snapshot(&mut self) -> Vec<T> {
        todo!()
    }

    pub fn recent(&mut self, count: i32) -> Vec<T> {
        let _ = count;
        todo!()
    }
}

impl<T: Clone> Default for Entries<T> {
    fn default() -> Self {
        Self::new()
    }
}

impl<T: Clone> std::ops::Deref for Entries<T> {
    type Target = Vec<T>;

    fn deref(&self) -> &Self::Target {
        todo!()
    }
}

impl<T: Clone> std::ops::DerefMut for Entries<T> {
    fn deref_mut(&mut self) -> &mut Self::Target {
        todo!()
    }
}
