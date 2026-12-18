use crate::PendingParcel;

#[derive(Debug, Clone, PartialEq)]
pub struct Parcel<T> {
    pub content: T,
}

impl<T: Clone + 'static> Parcel<T> {
    pub fn open(&self) -> T {
        todo!()
    }

    pub fn wrap<U: Clone + 'static>(&self, map: impl FnMut(T) -> U + 'static) -> PendingParcel<U> {
        let _ = map;
        todo!()
    }
}
