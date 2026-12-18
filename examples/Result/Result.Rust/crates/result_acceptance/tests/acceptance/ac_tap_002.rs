use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcTap002;

#[test]
fn check() {
    with_every_sample!(observe_failures[_]);
}

fn observe_failures<T: Sample>() {
    let mut seen = Vec::new();
    let failure = ValidatedResult::<T>::failure(error(1));
    expect!(
        AcTap002,
        failure.tap_error(|errors| seen.push(errors)) == failure
    );
    let success = ValidatedResult::success(sample::<T>());
    expect!(
        AcTap002,
        success.tap_error(|errors| seen.push(errors)) == success
    );
    expect!(AcTap002, seen == [vec![error(1)]]);

    let mut typed_seen = Vec::new();
    let typed_failure = TypedResult::<T, String>::failure("e".into());
    expect!(
        AcTap002,
        typed_failure.tap_error(|e| typed_seen.push(e)) == typed_failure
    );
    let typed_success = TypedResult::<T, String>::success(sample());
    expect!(
        AcTap002,
        typed_success.tap_error(|e| typed_seen.push(e)) == typed_success
    );
    expect!(AcTap002, typed_seen == ["e"]);
}
