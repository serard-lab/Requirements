use result::ValidatedResult;
use result_acceptance::{Sample, error, expect, with_every_sample};
use result_requirements::ids::AcEnsure003;

#[test]
fn check() {
    with_every_sample!(ensure_passes_failures[_]);
}

fn ensure_passes_failures<T: Sample>() {
    let mut calls = 0;
    let failure = ValidatedResult::<T>::failure(error(1));
    let fixed = failure.ensure(
        |_| {
            calls += 1;
            false
        },
        || error(9),
    );
    expect!(AcEnsure003, fixed == failure);
    let computed = failure.ensure_from_value(
        |_| {
            calls += 1;
            false
        },
        |_| error(9),
    );
    expect!(AcEnsure003, computed == failure);
    expect!(AcEnsure003, calls == 0);
}
