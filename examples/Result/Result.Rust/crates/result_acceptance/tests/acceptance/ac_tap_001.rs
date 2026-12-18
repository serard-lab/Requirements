use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcTap001;

#[test]
fn check() {
    with_every_sample!(observe_successes[_]);
}

fn observe_successes<T: Sample>() {
    let value = sample::<T>();
    let mut seen = Vec::new();
    let success = ValidatedResult::success(value.clone());
    expect!(AcTap001, success.tap(|v| seen.push(v)) == success);
    let failure = ValidatedResult::<T>::failure(error(1));
    expect!(AcTap001, failure.tap(|v| seen.push(v)) == failure);
    let typed_success = TypedResult::<T, String>::success(value.clone());
    expect!(
        AcTap001,
        typed_success.tap(|v| seen.push(v)) == typed_success
    );
    let typed_failure = TypedResult::<T, String>::failure("e".into());
    expect!(
        AcTap001,
        typed_failure.tap(|v| seen.push(v)) == typed_failure
    );
    expect!(AcTap001, seen == [value.clone(), value]);
}
