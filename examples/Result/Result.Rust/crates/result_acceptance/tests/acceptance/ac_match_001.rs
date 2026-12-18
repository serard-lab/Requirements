use result::{Result, TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcMatch001;

#[test]
fn check() {
    with_every_sample!(call_one_branch [_ _]);
}

fn call_one_branch<T: Sample, E: Sample>() {
    expect!(
        AcMatch001,
        Result::success().r#match(|| "success", || "failure") == "success"
    );
    expect!(
        AcMatch001,
        Result::failure().r#match(|| "success", || "failure") == "failure"
    );

    let value = sample::<T>();
    expect!(
        AcMatch001,
        ValidatedResult::success(value.clone()).r#match(Some, |_| None) == Some(value.clone())
    );
    expect!(
        AcMatch001,
        ValidatedResult::<T>::failure(error(1)).r#match(|_| Vec::new(), |errors| errors)
            == [error(1)]
    );

    expect!(
        AcMatch001,
        TypedResult::<T, E>::success(value.clone()).r#match(Some, |_| None) == Some(value)
    );
    let typed_error = sample::<E>();
    expect!(
        AcMatch001,
        TypedResult::<T, E>::failure(typed_error.clone()).r#match(|_| None, Some)
            == Some(typed_error)
    );
}
