use result::{TypedResult, ValidatedResult};
use result_acceptance::{
    InvalidOperation, Sample, error, expect, panic_message, sample, with_every_sample,
};
use result_requirements::ids::AcValue001;

#[test]
fn check() {
    with_every_sample!(throw_without_value[_]);
}

fn throw_without_value<T: Sample>() {
    let value = sample::<T>();
    expect!(
        AcValue001,
        ValidatedResult::success(value.clone()).value_or_throw() == value
    );
    expect!(
        AcValue001,
        TypedResult::<T, String>::success(value.clone()).value_or_throw() == value
    );
    // Rust throws by panicking.
    let message = panic_message(|| drop(ValidatedResult::<T>::failure(error(1)).value_or_throw()));
    expect!(
        AcValue001,
        message.as_deref() == Some("Cannot get value from a failed result.")
    );
    // The message of a typed failure names its error.
    let thrown = InvalidOperation::Plain("boom".into());
    let message = panic_message(|| {
        drop(TypedResult::<T, InvalidOperation>::failure(thrown.clone()).value_or_throw())
    });
    expect!(
        AcValue001,
        message.is_some_and(|message| message.contains(&thrown.to_string()))
    );
}
