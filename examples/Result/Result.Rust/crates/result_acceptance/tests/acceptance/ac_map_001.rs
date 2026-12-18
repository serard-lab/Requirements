use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, expect, sample, with_every_sample};
use result_requirements::ids::AcMap001;

#[test]
fn check() {
    with_every_sample!(transform_value [_ _]);
}

fn transform_value<T: Sample, U: Sample>() {
    let expected = U::of(84);
    let validated = ValidatedResult::success(sample::<T>()).map(|_| expected.clone());
    expect!(
        AcMap001,
        validated.is_success() && validated.value() == Some(&expected)
    );
    let typed = TypedResult::<T, String>::success(sample()).map(|_| expected.clone());
    expect!(AcMap001, typed == TypedResult::success(expected.clone()));
}
