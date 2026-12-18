use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcMap002;

#[test]
fn check() {
    with_every_sample!(map_passes_failures [_ _]);
}

fn map_passes_failures<U: Sample, E: Sample>() {
    let mut calls = 0;
    let validated = ValidatedResult::<String>::failure(error(1)).map(|_| {
        calls += 1;
        sample::<U>()
    });
    expect!(
        AcMap002,
        validated.is_failure() && validated.validation_results() == [error(1)]
    );
    let typed_error = sample::<E>();
    let typed = TypedResult::<String, E>::failure(typed_error.clone()).map(|_| {
        calls += 1;
        sample::<U>()
    });
    expect!(AcMap002, typed == TypedResult::failure(typed_error));
    expect!(AcMap002, calls == 0);
}
