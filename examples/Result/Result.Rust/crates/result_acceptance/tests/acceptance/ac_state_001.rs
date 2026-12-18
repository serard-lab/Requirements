use result::{IResult, Result, TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, sample, with_every_sample};
use result_requirements::ids::AcState001;

#[test]
fn check() {
    with_every_sample!(report_state [_ _]);
}

fn report_state<T: Sample, E: Sample>() {
    let all: Vec<Box<dyn IResult>> = vec![
        Box::new(Result::success()),
        Box::new(Result::failure()),
        Box::new(ValidatedResult::success(sample::<T>())),
        Box::new(ValidatedResult::<T>::failure(error(1))),
        Box::new(TypedResult::<T, E>::success(sample())),
        Box::new(TypedResult::<T, E>::failure(sample())),
    ];
    expect!(
        AcState001,
        all.iter()
            .map(|result| result.is_success())
            .eq([true, false, true, false, true, false])
    );
    expect!(
        AcState001,
        all.iter()
            .all(|result| result.is_failure() == !result.is_success())
    );
}
