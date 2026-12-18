use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, expect, sample, with_every_sample};
use result_requirements::ids::AcState002;

#[test]
fn check() {
    with_every_sample!(hold_value [_ _]);
}

fn hold_value<T: Sample, E: Sample>() {
    let value = sample::<T>();
    let validated = ValidatedResult::success(value.clone());
    expect!(
        AcState002,
        validated.is_success() && validated.value() == Some(&value)
    );
    expect!(
        AcState002,
        validated.validation_results().is_empty() && validated.validation_result().is_none()
    );
    let typed = TypedResult::<T, E>::success(value.clone());
    expect!(
        AcState002,
        typed.is_success() && typed.value() == Some(&value)
    );
}
