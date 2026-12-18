use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcRecover001;

#[test]
fn check() {
    with_every_sample!(recover_from_failures [_ _]);
}

fn recover_from_failures<T: Sample, E: Sample>() {
    let fallback = T::of(7);
    let mut seen = Vec::new();
    let recovered = ValidatedResult::<T>::failure(error(1)).recover(|errors| {
        seen.push(errors);
        fallback.clone()
    });
    expect!(
        AcRecover001,
        recovered == ValidatedResult::success(fallback.clone())
    );
    expect!(AcRecover001, seen == [vec![error(1)]]);
    let success = ValidatedResult::success(sample::<T>());
    let kept = success.recover(|errors| {
        seen.push(errors);
        fallback.clone()
    });
    expect!(AcRecover001, kept == success && seen.len() == 1);

    let typed_error = sample::<E>();
    let mut typed_seen = Vec::new();
    let typed_recovered = TypedResult::<T, E>::failure(typed_error.clone()).recover(|e| {
        typed_seen.push(e);
        fallback.clone()
    });
    expect!(
        AcRecover001,
        typed_recovered == TypedResult::success(fallback.clone())
    );
    let typed_success = TypedResult::<T, E>::success(sample());
    let typed_kept = typed_success.recover(|e| {
        typed_seen.push(e);
        fallback.clone()
    });
    expect!(AcRecover001, typed_kept == typed_success);
    expect!(AcRecover001, typed_seen == [typed_error]);
}
