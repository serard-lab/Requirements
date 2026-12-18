use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, count, error, expect, length, sample, with_every_sample};
use result_requirements::ids::AcValue003;

#[test]
fn check() {
    with_every_sample!(compute_fallback[_]);
}

fn compute_fallback<T: Sample>() {
    let value = sample::<T>();
    let mut seen = Vec::new();
    let success = ValidatedResult::success(value.clone()).value_or_else(|errors| {
        seen.push(errors.len().to_string());
        T::of(count(errors.len()) + 10)
    });
    expect!(AcValue003, success == value);
    let failure = ValidatedResult::<T>::failure(error(1)).value_or_else(|errors| {
        seen.push(errors.len().to_string());
        T::of(count(errors.len()) + 10)
    });
    expect!(AcValue003, failure == T::of(11));
    let typed_success = TypedResult::<T, String>::success(value.clone()).value_or_else(|e| {
        seen.push(e.clone());
        T::of(length(&e) + 10)
    });
    expect!(AcValue003, typed_success == value);
    let typed_failure = TypedResult::<T, String>::failure("ee".into()).value_or_else(|e| {
        seen.push(e.clone());
        T::of(length(&e) + 10)
    });
    expect!(AcValue003, typed_failure == T::of(12));
    expect!(AcValue003, seen == ["1", "ee"]);
}
