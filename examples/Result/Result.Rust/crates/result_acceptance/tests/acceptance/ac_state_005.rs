use std::collections::HashSet;
use std::hash::{DefaultHasher, Hash, Hasher};

use result::{Result, TypedResult};
use result_acceptance::{Sample, expect, with_every_sample};
use result_requirements::ids::AcState005;

#[test]
fn check() {
    with_every_sample!(compare_as_values[_]);
}

fn hash(value: &impl Hash) -> u64 {
    let mut hasher = DefaultHasher::new();
    value.hash(&mut hasher);
    hasher.finish()
}

fn compare_as_values<T: Sample>() {
    expect!(
        AcState005,
        Result::success() == Result::success() && Result::failure() == Result::failure()
    );
    expect!(AcState005, Result::success() != Result::failure());
    expect!(
        AcState005,
        hash(&Result::success()) == hash(&Result::success())
    );
    expect!(
        AcState005,
        HashSet::from([Result::success(), Result::failure(), Result::success()]).len() == 2
    );

    let success = |number| TypedResult::<T, String>::success(T::of(number));
    let failure = |error: &str| TypedResult::<T, String>::failure(error.to_string());
    expect!(AcState005, success(1) == success(1));
    expect!(AcState005, success(1) != success(2));
    expect!(AcState005, failure("e") == failure("e"));
    expect!(AcState005, failure("e1") != failure("e2"));
    expect!(AcState005, success(1) != failure("e"));
    expect!(AcState005, hash(&success(1)) == hash(&success(1)));
}
