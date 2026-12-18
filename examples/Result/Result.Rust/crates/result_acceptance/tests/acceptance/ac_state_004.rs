use result::TypedResult;
use result_acceptance::{Sample, expect, sample, with_every_sample};
use result_requirements::ids::AcState004;

#[test]
fn check() {
    with_every_sample!(hold_error [_ _]);
}

fn hold_error<T: Sample, E: Sample>() {
    let error = sample::<E>();
    let failure = TypedResult::<T, E>::failure(error.clone());
    expect!(
        AcState004,
        failure.is_failure() && failure.error() == Some(&error)
    );
}
