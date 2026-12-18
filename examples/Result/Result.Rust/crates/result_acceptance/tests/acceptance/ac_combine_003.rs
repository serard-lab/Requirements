use result::{Result, ValidatedResult};
use result_acceptance::{error, expect};
use result_requirements::ids::AcCombine003;

#[test]
fn check() {
    let merged = Result::combine2(
        &ValidatedResult::<i32>::failure(error(1)),
        &ValidatedResult::<String>::failure(error(2)),
    );
    let expected = vec![error(1), error(2)];
    expect!(
        AcCombine003,
        merged.map(|pair| pair.0).validation_results() == expected
    );
    expect!(
        AcCombine003,
        merged
            .bind(|pair| ValidatedResult::success(pair.0))
            .validation_results()
            == expected
    );
    let mut seen = Vec::new();
    let _ = merged.recover(|errors| {
        seen.push(errors);
        (0, String::new())
    });
    let _ = merged.tap_error(|errors| seen.push(errors));
    let _ = merged.value_or_else(|errors| {
        seen.push(errors);
        (0, String::new())
    });
    expect!(
        AcCombine003,
        seen.len() == 3 && seen.iter().all(|errors| *errors == expected)
    );
}
