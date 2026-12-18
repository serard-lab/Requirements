use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcBind002;

#[test]
fn check() {
    with_every_sample!(stop_at_failures [_ _]);
}

fn stop_at_failures<U: Sample, E: Sample>() {
    let mut calls = 0;
    let validated = ValidatedResult::<String>::failure(error(1)).bind(|_| {
        calls += 1;
        ValidatedResult::success(sample::<U>())
    });
    expect!(
        AcBind002,
        validated.is_failure() && validated.validation_results() == [error(1)]
    );
    let typed_error = sample::<E>();
    let typed = TypedResult::<String, E>::failure(typed_error.clone()).bind(|_| {
        calls += 1;
        TypedResult::success(sample::<U>())
    });
    expect!(AcBind002, typed == TypedResult::failure(typed_error));
    expect!(AcBind002, calls == 0);
}
