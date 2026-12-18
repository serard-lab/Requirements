use result::{Result, TypedResult};
use result_acceptance::{InvalidOperation, Sample, expect, sample, with_every_sample};
use result_requirements::ids::AcTry001;

#[test]
fn check() {
    with_every_sample!(return_the_value[_]);
}

fn return_the_value<T: Sample>() {
    let value = sample::<T>();
    let returned = value.clone();
    expect!(
        AcTry001,
        Result::from_try::<T, InvalidOperation>(move || returned) == TypedResult::success(value)
    );
}
