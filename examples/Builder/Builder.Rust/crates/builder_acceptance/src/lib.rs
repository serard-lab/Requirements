//! What the acceptance tests share: the helpers and the builders of the specification. The tests are in
//! tests/acceptance, one module per criterion.

pub mod targets;

use std::any::Any;
use std::fmt::{Debug, Display};
use std::future::{Future, IntoFuture};
use std::hash::Hash;
use std::pin::{Pin, pin};
use std::sync::atomic::{AtomicUsize, Ordering};
use std::sync::{Arc, Mutex};
use std::task::{Context, Poll, Waker};
use std::time::{Duration, Instant};

use builder::result::{TypedResult, ValidatedResult};
use builder::{
    AbstractBuilder, AbstractBuilderState, AbstractResultBuilder, BuildError, BuildFuture,
    CancellationToken, IReferenceBuilder, MemberName, Reference, ValidationResult, VisitedObjects,
};

// ---- Helpers ----

/// A type that the generic checks run with. The specification names two: integers and text.
pub trait Sample: Clone + Debug + Display + PartialEq + Eq + Hash + Send + Sync + 'static {
    /// 42 gives 42, or "value-42".
    fn of(number: i32) -> Self;
}

impl Sample for i32 {
    fn of(number: i32) -> Self {
        number
    }
}

impl Sample for String {
    fn of(number: i32) -> Self {
        format!("value-{number}")
    }
}

/// Runs a future to its end on this thread, as the specification's `Samples.Wait` does with a task.
pub fn wait<F: IntoFuture>(future: F) -> F::Output {
    let mut future = pin!(future.into_future());
    let mut context = Context::from_waker(Waker::noop());
    loop {
        if let Poll::Ready(output) = future.as_mut().poll(&mut context) {
            return output;
        }
        std::thread::yield_now();
    }
}

/// Runs futures together and returns their outputs in order, as C#'s `Task.WhenAll`.
pub fn join_all<F: Future>(
    futures: impl IntoIterator<Item = F>,
) -> impl Future<Output = Vec<F::Output>> {
    let mut futures: Vec<Pin<Box<F>>> = futures.into_iter().map(Box::pin).collect();
    let mut outputs: Vec<Option<F::Output>> = futures.iter().map(|_| None).collect();
    std::future::poll_fn(move |context| {
        for (future, output) in futures.iter_mut().zip(outputs.iter_mut()) {
            if output.is_none()
                && let Poll::Ready(value) = future.as_mut().poll(context)
            {
                *output = Some(value);
            }
        }
        if outputs.iter().all(Option::is_some) {
            Poll::Ready(
                outputs
                    .iter_mut()
                    .map(|output| output.take().expect("a output"))
                    .collect(),
            )
        } else {
            Poll::Pending
        }
    })
}

/// A future that is ready once the time has passed, as C#'s `Task.Delay`.
pub fn delay(duration: Duration) -> impl Future<Output = ()> {
    let end = Instant::now() + duration;
    std::future::poll_fn(move |context| {
        if Instant::now() >= end {
            Poll::Ready(())
        } else {
            context.waker().wake_by_ref();
            Poll::Pending
        }
    })
}

/// What an action panics with, or None, as the specification's `Samples.Thrown`.
pub fn thrown(action: impl FnOnce()) -> Option<Box<dyn Any + Send>> {
    std::panic::catch_unwind(std::panic::AssertUnwindSafe(action)).err()
}

/// The message of a panic with text, or None for one with another payload.
pub fn message(payload: &(dyn Any + Send)) -> Option<String> {
    payload.downcast_ref::<String>().cloned().or_else(|| {
        payload
            .downcast_ref::<&str>()
            .map(|message| (*message).to_string())
    })
}

/// Whether an action panics with this message, as a C# method throws `InvalidOperationException` and others.
pub fn panics_with(message_text: &str, action: impl FnOnce()) -> bool {
    thrown(action).is_some_and(|payload| message(payload.as_ref()).as_deref() == Some(message_text))
}

/// Whether an action panics with an error of this type, as a C# method throws an exception of a class.
pub fn panics_with_a<TError: Any>(action: impl FnOnce()) -> bool {
    thrown(action).is_some_and(|payload| payload.is::<TError>())
}

/// The messages of a validation error, which joins them with "; ".
pub fn messages(error: &builder::result::ValidationError) -> Vec<String> {
    error
        .error_message
        .as_deref()
        .unwrap_or_default()
        .split("; ")
        .map(ToString::to_string)
        .collect()
}

/// The same strings, in any order: a validation does not order its members.
pub fn same<TText: AsRef<str>>(actual: &[String], expected: &[TText]) -> bool {
    let mut actual: Vec<&str> = actual.iter().map(String::as_str).collect();
    let mut expected: Vec<&str> = expected.iter().map(AsRef::as_ref).collect();
    actual.sort_unstable();
    expected.sort_unstable();
    actual == expected
}

/// Fails the test with the criterion's reason unless the condition holds, as the specification's `Expect`.
#[macro_export]
macro_rules! expect {
    ($criterion:ty, $condition:expr) => {
        assert!($condition, "{}", <$criterion>::FAILURE)
    };
}

/// Calls a generic check with every sample type.
#[macro_export]
macro_rules! with_every_sample {
    ($check:ident) => {
        $check::<i32>();
        $check::<String>();
    };
}

/// The error of the typed builds, as C#'s `InvalidOperationException`.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct InvalidOperation(pub String);

impl Display for InvalidOperation {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.0)
    }
}

impl std::error::Error for InvalidOperation {}

impl From<String> for InvalidOperation {
    fn from(message: String) -> Self {
        Self(message)
    }
}

/// The message of a validation, as the builders use it for their errors.
fn failure_message(validation_result: &ValidatedResult<ValidationResult>) -> String {
    validation_result
        .value_or_throw()
        .to_validation_error()
        .error_message
        .unwrap_or_default()
}

// ---- The probe ----

/// What a probe does in place of its instantiation.
pub type ProbeInstantiate = Box<
    dyn for<'a> Fn(
        &'a ProbeBuilder,
        &'a Reference<String>,
        &'a VisitedObjects,
        Option<&'a CancellationToken>,
    ) -> BuildFuture<'a, ValidatedResult<Reference<String>>>,
>;

/// A builder of strings whose hooks the criteria choose, and which records the calls to them.
pub struct ProbeBuilder {
    state: AbstractBuilderState<String>,
    calls: Mutex<Vec<&'static str>>,
    on_validate: Option<Box<dyn Fn() -> ValidatedResult<ValidationResult>>>,
    on_instantiate: Option<ProbeInstantiate>,
}

impl ProbeBuilder {
    /// A probe that validates without errors, then makes "made" after 20 ms.
    pub fn new() -> Self {
        Self {
            state: AbstractBuilderState::new(),
            calls: Mutex::new(Vec::new()),
            on_validate: None,
            on_instantiate: None,
        }
    }

    /// A probe whose validation returns what the function returns.
    #[must_use]
    pub fn with_validate(
        mut self,
        validate: impl Fn() -> ValidatedResult<ValidationResult> + 'static,
    ) -> Self {
        self.on_validate = Some(Box::new(validate));
        self
    }

    /// A probe whose instantiation is the function's.
    #[must_use]
    pub fn with_instantiate<F>(mut self, instantiate: F) -> Self
    where
        F: for<'a> Fn(
                &'a ProbeBuilder,
                &'a Reference<String>,
                &'a VisitedObjects,
                Option<&'a CancellationToken>,
            ) -> BuildFuture<'a, ValidatedResult<Reference<String>>>
            + 'static,
    {
        self.on_instantiate = Some(Box::new(instantiate));
        self
    }

    pub fn calls(&self) -> Vec<&'static str> {
        self.calls.lock().expect("the calls").clone()
    }

    pub fn validations(&self) -> usize {
        self.calls()
            .iter()
            .filter(|call| **call == "validate")
            .count()
    }

    pub fn instantiations(&self) -> usize {
        self.calls()
            .iter()
            .filter(|call| **call == "instantiate")
            .count()
    }

    /// A validation that holds one error per message, all about the member Name of the probe.
    pub fn invalid(messages: &[&str]) -> ValidatedResult<ValidationResult> {
        let validation = ValidationResult::new();
        for message in messages {
            validation.add_error(&MemberName::of::<ProbeBuilder>("Name"), *message);
        }
        ValidatedResult::success(validation)
    }

    fn record(&self, call: &'static str) {
        self.calls.lock().expect("the calls").push(call);
    }
}

impl Default for ProbeBuilder {
    fn default() -> Self {
        Self::new()
    }
}

impl AbstractBuilder for ProbeBuilder {
    type Class = String;

    fn abstract_builder_state(&self) -> &AbstractBuilderState<String> {
        &self.state
    }

    fn build_exception(
        &self,
        _validation_result: &ValidatedResult<ValidationResult>,
    ) -> BuildError {
        "probe".into()
    }

    async fn instantiate(
        &self,
        reference: &Reference<String>,
        visited_objects: &VisitedObjects,
        cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<Reference<String>> {
        self.record("instantiate");
        if let Some(instantiate) = &self.on_instantiate {
            return instantiate(self, reference, visited_objects, cancellation_token).await;
        }
        delay(Duration::from_millis(20)).await;
        ValidatedResult::success(reference.resolve("made".to_string()))
    }

    async fn validate_async(
        &self,
        _cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<ValidationResult> {
        self.record("validate");
        self.on_validate.as_ref().map_or_else(
            || ValidatedResult::success(ValidationResult::new()),
            |validate| validate(),
        )
    }
}

/// A builder of strings that fails with an `InvalidOperation` in typed builds.
pub struct TypedProbeBuilder {
    state: AbstractBuilderState<String>,
    errors: Vec<String>,
    instantiations: AtomicUsize,
}

impl TypedProbeBuilder {
    /// A builder whose validation finds these errors about its member Name.
    pub fn new(errors: &[&str]) -> Self {
        Self {
            state: AbstractBuilderState::new(),
            errors: errors.iter().map(ToString::to_string).collect(),
            instantiations: AtomicUsize::new(0),
        }
    }

    pub fn instantiations(&self) -> usize {
        self.instantiations.load(Ordering::SeqCst)
    }

    /// The error of an untyped build: the typed one.
    pub fn untyped_exception(&self, validation: &ValidatedResult<ValidationResult>) -> BuildError {
        self.build_exception(validation)
    }
}

impl AbstractBuilder for TypedProbeBuilder {
    type Class = String;

    fn abstract_builder_state(&self) -> &AbstractBuilderState<String> {
        &self.state
    }

    /// The typed error, as C# seals it.
    fn build_exception(&self, validation_result: &ValidatedResult<ValidationResult>) -> BuildError {
        Box::new(self.typed_build_exception(validation_result))
    }

    async fn instantiate(
        &self,
        reference: &Reference<String>,
        _visited_objects: &VisitedObjects,
        _cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<Reference<String>> {
        ValidatedResult::success(reference.resolve("untyped".to_string()))
    }

    async fn validate_async(
        &self,
        _cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<ValidationResult> {
        let validation = ValidationResult::new();
        for error in &self.errors {
            validation.add_error(&MemberName::of::<TypedProbeBuilder>("Name"), error.clone());
        }
        ValidatedResult::success(validation)
    }
}

impl AbstractResultBuilder<InvalidOperation> for TypedProbeBuilder {
    fn typed_build_exception(
        &self,
        validation_result: &ValidatedResult<ValidationResult>,
    ) -> InvalidOperation {
        InvalidOperation(failure_message(validation_result))
    }

    async fn instantiate_async(
        &self,
        _cancellation_token: Option<&CancellationToken>,
    ) -> TypedResult<String, InvalidOperation> {
        self.instantiations.fetch_add(1, Ordering::SeqCst);
        TypedResult::success("typed".to_string())
    }
}

// ---- Items ----

/// An item of the collections. Items count by identity, as C#'s objects do: an equal item is another item.
#[derive(Debug, Clone)]
pub struct Item(Arc<String>);

impl Item {
    pub fn new(name: &str) -> Self {
        Self(Arc::new(name.to_string()))
    }

    pub fn name(&self) -> &str {
        &self.0
    }
}

impl PartialEq for Item {
    fn eq(&self, other: &Self) -> bool {
        Arc::ptr_eq(&self.0, &other.0)
    }
}

/// A builder of items, which counts its instantiations.
#[derive(Default)]
pub struct ItemBuilder {
    state: AbstractBuilderState<Item>,
    name: Option<String>,
    invalid: bool,
    instantiations: AtomicUsize,
}

impl ItemBuilder {
    pub fn new() -> Self {
        Self::default()
    }

    pub fn with_name(&mut self, value: &str) -> &mut Self {
        self.name = Some(value.to_string());
        self
    }

    /// Makes the validation fail.
    pub fn invalid(&mut self) -> &mut Self {
        self.invalid = true;
        self
    }

    pub fn instantiations(&self) -> usize {
        self.instantiations.load(Ordering::SeqCst)
    }
}

/// A builder of an item with this name.
pub fn named_item(name: &str) -> ItemBuilder {
    let mut builder = ItemBuilder::new();
    builder.with_name(name);
    builder
}

impl AbstractBuilder for ItemBuilder {
    type Class = Item;

    fn abstract_builder_state(&self) -> &AbstractBuilderState<Item> {
        &self.state
    }

    fn build_exception(
        &self,
        _validation_result: &ValidatedResult<ValidationResult>,
    ) -> BuildError {
        "item".into()
    }

    async fn instantiate(
        &self,
        reference: &Reference<Item>,
        _visited_objects: &VisitedObjects,
        _cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<Reference<Item>> {
        self.instantiations.fetch_add(1, Ordering::SeqCst);
        ValidatedResult::success(
            reference.resolve(Item::new(self.name.as_deref().unwrap_or("default"))),
        )
    }

    async fn validate_async(
        &self,
        _cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<ValidationResult> {
        let validation = ValidationResult::new();
        if self.invalid {
            validation.add_error(&MemberName::of::<ItemBuilder>("Name"), "invalid item");
        }
        ValidatedResult::success(validation)
    }
}

// ---- Teams ----

/// A team, whose members refer to it.
#[derive(Debug, Clone)]
pub struct Team(Arc<TeamState>);

#[derive(Debug)]
pub struct TeamState {
    name: String,
    members: Mutex<Vec<Member>>,
}

impl Team {
    pub fn name(&self) -> &str {
        &self.0.name
    }

    pub fn members(&self) -> Vec<Member> {
        self.0.members.lock().expect("the members").clone()
    }
}

impl PartialEq for Team {
    fn eq(&self, other: &Self) -> bool {
        Arc::ptr_eq(&self.0, &other.0)
    }
}

/// A member of a team.
#[derive(Debug, Clone)]
pub struct Member(Arc<MemberState>);

#[derive(Debug)]
pub struct MemberState {
    name: String,
    team: Mutex<Option<Team>>,
}

impl Member {
    pub fn name(&self) -> &str {
        &self.0.name
    }

    pub fn team(&self) -> Option<Team> {
        self.0.team.lock().expect("the team").clone()
    }
}

/// A builder of a team and its members, which build their team in turn.
pub struct TeamBuilder {
    state: AbstractBuilderState<Team>,
    name: String,
    members: Vec<String>,
}

impl TeamBuilder {
    pub fn new(name: &str, members: &[&str]) -> Self {
        Self {
            state: AbstractBuilderState::new(),
            name: name.to_string(),
            members: members.iter().map(ToString::to_string).collect(),
        }
    }
}

impl AbstractBuilder for TeamBuilder {
    type Class = Team;

    fn abstract_builder_state(&self) -> &AbstractBuilderState<Team> {
        &self.state
    }

    fn build_exception(
        &self,
        _validation_result: &ValidatedResult<ValidationResult>,
    ) -> BuildError {
        "team".into()
    }

    async fn instantiate(
        &self,
        reference: &Reference<Team>,
        visited_objects: &VisitedObjects,
        cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<Reference<Team>> {
        let team = Team(Arc::new(TeamState {
            name: self.name.clone(),
            members: Mutex::new(Vec::new()),
        }));
        reference.resolve(team.clone());
        for member in &self.members {
            let built = MemberBuilder::new(member, self)
                .build_async(Some(visited_objects), cancellation_token)
                .await;
            if let Some(error) = built.validation_result() {
                return ValidatedResult::failure(error.clone());
            }
            team.0
                .members
                .lock()
                .expect("the members")
                .push(built.value_or_throw().resolved());
        }
        ValidatedResult::success(reference.clone())
    }

    async fn validate_async(
        &self,
        _cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<ValidationResult> {
        ValidatedResult::success(ValidationResult::new())
    }
}

/// A builder of a member, which builds the member's team.
pub struct MemberBuilder<'a> {
    state: AbstractBuilderState<Member>,
    name: String,
    team: &'a TeamBuilder,
}

impl<'a> MemberBuilder<'a> {
    pub fn new(name: &str, team: &'a TeamBuilder) -> Self {
        Self {
            state: AbstractBuilderState::new(),
            name: name.to_string(),
            team,
        }
    }
}

impl AbstractBuilder for MemberBuilder<'_> {
    type Class = Member;

    fn abstract_builder_state(&self) -> &AbstractBuilderState<Member> {
        &self.state
    }

    fn build_exception(
        &self,
        _validation_result: &ValidatedResult<ValidationResult>,
    ) -> BuildError {
        "member".into()
    }

    async fn instantiate(
        &self,
        reference: &Reference<Member>,
        visited_objects: &VisitedObjects,
        cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<Reference<Member>> {
        let member = Member(Arc::new(MemberState {
            name: self.name.clone(),
            team: Mutex::new(None),
        }));
        reference.resolve(member.clone());
        let built = self
            .team
            .build_async(Some(visited_objects), cancellation_token)
            .await;
        if let Some(error) = built.validation_result() {
            return ValidatedResult::failure(error.clone());
        }
        *member.0.team.lock().expect("the team") = Some(built.value_or_throw().resolved());
        ValidatedResult::success(reference.clone())
    }

    async fn validate_async(
        &self,
        _cancellation_token: Option<&CancellationToken>,
    ) -> ValidatedResult<ValidationResult> {
        ValidatedResult::success(ValidationResult::new())
    }
}
