use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcBind001;

#[test]
fn check() {
    with_every_sample!(chain_successes [_ _]);
}

fn chain_successes<T: Sample, U: Sample>() {
    let value = sample::<T>();
    let next = ValidatedResult::success(U::of(7));
    let stop = ValidatedResult::<U>::failure(error(2));
    expect!(
        AcBind001,
        ValidatedResult::success(value.clone()).bind(|_| next.clone()) == next
    );
    expect!(
        AcBind001,
        ValidatedResult::success(value.clone()).bind(|_| stop.clone()) == stop
    );
    let mut received = Vec::new();
    let _ = ValidatedResult::success(value.clone()).bind(|x| {
        received.push(x);
        next.clone()
    });
    expect!(AcBind001, received == [value.clone()]);

    let typed = TypedResult::<T, String>::success(value);
    expect!(
        AcBind001,
        typed.bind(|_| TypedResult::success(U::of(7))) == TypedResult::success(U::of(7))
    );
    expect!(
        AcBind001,
        typed.bind(|_| TypedResult::<U, String>::failure("stop".into()))
            == TypedResult::failure("stop".into())
    );
}
