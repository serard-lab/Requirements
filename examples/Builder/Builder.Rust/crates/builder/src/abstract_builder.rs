use std::future::poll_fn;
use std::pin::pin;
use std::task::Poll;

use result::ValidatedResult;
use result::ValidationError;

use crate::AbstractBuilderState;
use crate::BuildError;
use crate::BuildFuture;
use crate::BuilderId;
use crate::CancellationToken;
use crate::IBuilder;
use crate::IReferenceBuilder;
use crate::Reference;
use crate::ValidationResult;
use crate::VisitedObjects;

/// A builder of objects of one type, which C# writes as an abstract class. The implementer holds an
/// [`AbstractBuilderState`] and writes the hooks; [`IReferenceBuilder::build_async`] comes with the trait. It builds once:
/// it validates, then instantiates, and later builds return the same reference. Builds of a graph share visited
/// objects, and a builder met again in a graph returns its reference at once.
///
/// reference: BUILDER:OP-REFERENCE
/// build_async: BUILDER:OP-BUILD
#[allow(async_fn_in_trait)]
pub trait AbstractBuilder {
    /// The type of the objects that the builder builds.
    type Class: Clone;

    fn abstract_builder_state(&self) -> &AbstractBuilderState<Self::Class>;

    /// The error that stands for a failed validation.
    fn build_exception(&self, validation_result: &ValidatedResult<ValidationResult>) -> BuildError;

    /// Makes the object and resolves the given reference to it, or returns another reference that is resolved. The
    /// builder's validation succeeded before.
    async fn instantiate(
        &self,
        reference: &Reference<Self::Class>,
        visited_objects: &VisitedObjects,
        cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<Reference<Self::Class>>;

    /// Checks what the builder was given.
    async fn validate_async(
        &self,
        cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<ValidationResult>;
}

impl<TBuilder: AbstractBuilder> IBuilder for TBuilder {
    fn builder_id(&self) -> BuilderId {
        self.abstract_builder_state().id()
    }
}

impl<TBuilder: AbstractBuilder> IReferenceBuilder<TBuilder::Class> for TBuilder {
    /// # Panics
    ///
    /// When the token is cancelled before the build starts, with the message "The operation was canceled.", as C#'s
    /// `OperationCanceledException`. A built builder returns its reference whatever the token.
    fn build_async<'a>(
        &'a self,
        visited_objects: Option<&'a VisitedObjects>,
        cancellation_token: Option<&'a CancellationToken>,
    ) -> BuildFuture<'a, ValidatedResult<Reference<TBuilder::Class>>>
    where
        TBuilder::Class: 'a,
    {
        Box::pin(async move {
            let own;
            let visited_objects = if let Some(visited_objects) = visited_objects {
                visited_objects
            } else {
                own = VisitedObjects::new();
                &own
            };
            let state = self.abstract_builder_state();
            if visited_objects.is_builder_visited(state.id()) || state.reference().is_resolved() {
                return ValidatedResult::success(state.reference().clone());
            }
            let _build = lock(state.build_lock(), cancellation_token).await;
            if state.reference().is_resolved() {
                return ValidatedResult::success(state.reference().clone());
            }
            let validation = self.validate_async(cancellation_token).await;
            if AbstractBuilderState::<TBuilder::Class>::has_validation_errors(&validation) {
                return ValidatedResult::failure(
                    AbstractBuilderState::<TBuilder::Class>::to_failure_validation_result(
                        &validation,
                    ),
                );
            }
            instantiate_and_resolve(self, visited_objects, cancellation_token).await
        })
    }

    fn reference(&self) -> Reference<TBuilder::Class> {
        self.abstract_builder_state().reference().clone()
    }
}

/// Instantiates, and resolves the builder's reference when the hook returned another one.
async fn instantiate_and_resolve<TBuilder: AbstractBuilder>(
    builder: &TBuilder,
    visited_objects: &VisitedObjects,
    cancellation_token: Option<&CancellationToken>,
) -> ValidatedResult<Reference<TBuilder::Class>> {
    let reference = builder.abstract_builder_state().reference();
    let instantiated = builder
        .instantiate(reference, visited_objects, cancellation_token)
        .await;
    if instantiated.is_failure() {
        return instantiated;
    }
    let built = instantiated.value_or_throw();
    if built == *reference {
        return instantiated;
    }
    match built.try_resolved() {
        Some(referenced) => ValidatedResult::success(reference.resolve(referenced)),
        None => ValidatedResult::failure(ValidationError::new(
            "Instantiate must return the provided reference or a resolved reference.".to_string(),
            Vec::<String>::new(),
        )),
    }
}

/// Takes the build lock, unless the token is cancelled first.
async fn lock<'a>(
    build_lock: &'a tokio::sync::Mutex<()>,
    cancellation_token: Option<&CancellationToken>,
) -> tokio::sync::MutexGuard<'a, ()> {
    let Some(cancellation_token) = cancellation_token else {
        return build_lock.lock().await;
    };
    assert!(
        !cancellation_token.is_cancelled(),
        "The operation was canceled."
    );
    let mut locking = pin!(build_lock.lock());
    let mut cancelled = pin!(cancellation_token.cancelled());
    let guard = poll_fn(|context| {
        if let Poll::Ready(guard) = locking.as_mut().poll(context) {
            Poll::Ready(Some(guard))
        } else if cancelled.as_mut().poll(context).is_ready() {
            Poll::Ready(None)
        } else {
            Poll::Pending
        }
    })
    .await;
    guard.expect("The operation was canceled.")
}
