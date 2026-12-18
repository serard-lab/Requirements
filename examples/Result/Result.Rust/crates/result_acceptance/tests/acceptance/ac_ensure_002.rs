use result::{ValidatedResult, ValidationError};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcEnsure002;

#[test]
fn check() {
    with_every_sample!(reject_invalid_successes[_]);
}

fn reject_invalid_successes<T: Sample>() {
    let value = sample::<T>();
    let success = ValidatedResult::success(value.clone());
    let rejected = success.ensure(|_| false, || error(9));
    expect!(
        AcEnsure002,
        rejected.is_failure() && rejected.validation_results() == [error(9)]
    );
    let computed = success.ensure_from_value(
        |_| false,
        |v| ValidationError::new(format!("rejected {v}"), ["Value"]),
    );
    expect!(
        AcEnsure002,
        computed.is_failure()
            && computed.validation_results()
                == [ValidationError::new(format!("rejected {value}"), ["Value"])]
    );
}
