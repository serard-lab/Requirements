use std::panic::{AssertUnwindSafe, catch_unwind, panic_any};

use result::{Result, TypedResult};
use result_acceptance::{
    InvalidArgument, InvalidOperation, Sample, expect, sample, wait, with_every_sample, yield_once,
};
use result_requirements::ids::AcTry004;

#[test]
fn check() {
    with_every_sample!(wrap_asynchronously[_]);
}

fn wrap_asynchronously<T: Sample>() {
    let value = sample::<T>();
    let returned = value.clone();
    let success = wait(Result::from_try_async::<T, InvalidOperation>(
        async move || returned,
    ));
    expect!(AcTry004, success == TypedResult::success(value));

    let thrown = InvalidOperation::Plain("boom".into());
    let payload = thrown.clone();
    let failure = wait(Result::from_try_async::<T, InvalidOperation>(
        async move || -> T { panic_any(payload) },
    ));
    expect!(AcTry004, failure.error() == Some(&thrown));

    // Another error goes through, even after the factory has waited.
    let other = InvalidArgument("unexpected".into());
    let payload = other.clone();
    let caught = catch_unwind(AssertUnwindSafe(|| {
        wait(Result::from_try_async::<T, InvalidOperation>(
            async move || -> T {
                yield_once().await;
                panic_any(payload)
            },
        ))
    }));
    expect!(
        AcTry004,
        caught.is_err_and(|error| error.downcast_ref::<InvalidArgument>() == Some(&other))
    );
}
