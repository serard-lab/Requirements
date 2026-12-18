use std::panic::{catch_unwind, panic_any};

use result::Result;
use result_acceptance::{InvalidArgument, InvalidOperation, Sample, expect, with_every_sample};
use result_requirements::ids::AcTry003;

#[test]
fn check() {
    with_every_sample!(let_other_exceptions_through[_]);
}

fn let_other_exceptions_through<T: Sample>() {
    let thrown = InvalidArgument("unexpected".into());
    let payload = thrown.clone();
    let caught =
        catch_unwind(move || Result::from_try::<T, InvalidOperation>(move || panic_any(payload)));
    expect!(
        AcTry003,
        caught.is_err_and(|other| other.downcast_ref::<InvalidArgument>() == Some(&thrown))
    );
}
