use result::ValidatedResult;
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcEnsure001;

#[test]
fn check() {
    with_every_sample!(keep_valid_successes[_]);
}

fn keep_valid_successes<T: Sample>() {
    let success = ValidatedResult::success(sample::<T>());
    expect!(
        AcEnsure001,
        success.ensure(|_| true, || error(9)) == success
    );
    expect!(
        AcEnsure001,
        success.ensure_from_value(|_| true, |_| error(9)) == success
    );
}
