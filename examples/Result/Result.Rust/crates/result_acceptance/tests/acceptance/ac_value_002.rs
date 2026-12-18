use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcValue002;

#[test]
fn check() {
    with_every_sample!(fall_back_on_default[_]);
}

fn fall_back_on_default<T: Sample>() {
    let value = sample::<T>();
    let fallback = T::of(7);
    expect!(
        AcValue002,
        ValidatedResult::success(value.clone()).value_or_default(fallback.clone()) == value
    );
    expect!(
        AcValue002,
        ValidatedResult::<T>::failure(error(1)).value_or_default(fallback.clone()) == fallback
    );
    expect!(
        AcValue002,
        TypedResult::<T, String>::success(value.clone()).value_or_default(fallback.clone())
            == value
    );
    expect!(
        AcValue002,
        TypedResult::<T, String>::failure("e".into()).value_or_default(fallback.clone())
            == fallback
    );
}
