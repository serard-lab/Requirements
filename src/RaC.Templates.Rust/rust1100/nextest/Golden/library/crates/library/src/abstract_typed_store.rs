use crate::AbstractStore;
use crate::ITypedStore;

pub trait AbstractTypedStore<T, TError>: ITypedStore<T, TError> + AbstractStore<T>
where
    T: Clone,
    TError: Clone + std::error::Error,
{
}
