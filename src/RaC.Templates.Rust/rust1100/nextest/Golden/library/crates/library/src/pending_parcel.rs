use crate::Parcel;

#[derive(Debug)]
pub struct PendingParcel<T> {
    // The state goes here, in place of this field.
    _state: std::marker::PhantomData<T>,
}

impl<T: Clone + 'static> PendingParcel<T> {
    pub fn new(value: impl Future<Output = Parcel<T>> + 'static) -> Self {
        drop(value);
        todo!()
    }

    /// LIBRARY:OP-OPEN
    pub async fn open_async(self) -> T {
        todo!("LIBRARY:OP-OPEN")
    }
}

impl<T: Clone + 'static> IntoFuture for PendingParcel<T> {
    type Output = Parcel<T>;
    type IntoFuture = std::pin::Pin<Box<dyn Future<Output = Self::Output>>>;

    fn into_future(self) -> Self::IntoFuture {
        todo!()
    }
}
