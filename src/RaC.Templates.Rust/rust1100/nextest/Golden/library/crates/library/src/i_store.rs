#[allow(async_fn_in_trait)]
pub trait IStore<T: Clone> {
    async fn load_async(&mut self, token: Option<&tokio_util::sync::CancellationToken>) -> T;
    fn key(&mut self) -> String;
}
