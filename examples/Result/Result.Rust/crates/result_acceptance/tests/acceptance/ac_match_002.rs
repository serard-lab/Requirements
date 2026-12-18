use result::{Result, TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, wait, with_every_sample};
use result_requirements::ids::AcMatch002;

#[test]
fn check() {
    with_every_sample!(call_one_branch_async [_ _]);
}

fn call_one_branch_async<T: Sample, E: Sample>() {
    expect!(
        AcMatch002,
        wait(Result::success().match_async(async || "success", async || "failure")) == "success"
    );
    expect!(
        AcMatch002,
        wait(Result::failure().match_async(async || "success", async || "failure")) == "failure"
    );

    let value = sample::<T>();
    let success = ValidatedResult::success(value.clone());
    expect!(
        AcMatch002,
        wait(success.match_async(async |v| Some(v), async |_| None)) == Some(value.clone())
    );
    let failure = ValidatedResult::<T>::failure(error(1));
    expect!(
        AcMatch002,
        wait(failure.match_async(async |_| Vec::new(), async |errors| errors)) == [error(1)]
    );

    let typed_success = TypedResult::<T, E>::success(value.clone());
    expect!(
        AcMatch002,
        wait(typed_success.match_async(async |v| Some(v), async |_| None)) == Some(value)
    );
    let typed_error = sample::<E>();
    let typed_failure = TypedResult::<T, E>::failure(typed_error.clone());
    expect!(
        AcMatch002,
        wait(typed_failure.match_async(async |_| None, async |e| Some(e))) == Some(typed_error)
    );
}
