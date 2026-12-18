use std::panic::panic_any;

use result::Result;
use result_acceptance::{InvalidOperation, Sample, expect, with_every_sample};
use result_requirements::ids::AcTry002;

#[test]
fn check() {
    with_every_sample!(catch_expected_exception[_]);
}

fn catch_expected_exception<T: Sample>() {
    // Rust throws by panicking: the payload is the error.
    let thrown = InvalidOperation::Plain("boom".into());
    let payload = thrown.clone();
    let failure = Result::from_try::<T, InvalidOperation>(move || panic_any(payload));
    expect!(
        AcTry002,
        failure.is_failure() && failure.error() == Some(&thrown)
    );
    // A kind of the expected error is expected too, as a subclass of the expected exception is in C#.
    let subclass = InvalidOperation::ObjectDisposed("gone".into());
    let payload = subclass.clone();
    expect!(
        AcTry002,
        Result::from_try::<T, InvalidOperation>(move || panic_any(payload)).error()
            == Some(&subclass)
    );
}
