use crate::AbstractStoreState;
use crate::IStore;

/// load_async: LIBRARY:OP-LOAD
#[allow(async_fn_in_trait)]
pub trait AbstractStore<T: Clone>: IStore<T> {
    fn abstract_store_state(&self) -> &AbstractStoreState<T>;

    fn abstract_store_state_mut(&mut self) -> &mut AbstractStoreState<T>;

    async fn save_async(&mut self, value: T, token: Option<&tokio_util::sync::CancellationToken>) {
        let _ = value;
        let _ = token;
        todo!()
    }

    fn check(&mut self, value: T) -> Box<dyn std::error::Error>;
}
