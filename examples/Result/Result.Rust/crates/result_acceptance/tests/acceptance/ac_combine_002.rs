use result::{Result, ValidatedResult, ValidationError};
use result_acceptance::{error, expect};
use result_requirements::ids::AcCombine002;

/// The errors of combining the inputs, whose number is between 2 and 7.
fn combined(inputs: &[ValidatedResult<i32>]) -> Vec<ValidationError> {
    match inputs {
        [a, b] => Result::combine2(a, b).validation_results().to_vec(),
        [a, b, c] => Result::combine3(a, b, c).validation_results().to_vec(),
        [a, b, c, d] => Result::combine4(a, b, c, d).validation_results().to_vec(),
        [a, b, c, d, e] => Result::combine5(a, b, c, d, e)
            .validation_results()
            .to_vec(),
        [a, b, c, d, e, f] => Result::combine6(a, b, c, d, e, f)
            .validation_results()
            .to_vec(),
        [a, b, c, d, e, f, g] => Result::combine7(a, b, c, d, e, f, g)
            .validation_results()
            .to_vec(),
        _ => unreachable!("Combine takes 2 to 7 results"),
    }
}

#[test]
fn check() {
    // Every pattern of failures for each arity: the errors are those of the failed inputs, in the order of the inputs.
    for arity in 2..=7 {
        for pattern in 1..(1 << arity) {
            let inputs: Vec<_> = (0..arity)
                .map(|index| {
                    if pattern & (1 << index) != 0 {
                        ValidatedResult::failure(error(index + 1))
                    } else {
                        ValidatedResult::success(index)
                    }
                })
                .collect();
            let expected: Vec<_> = inputs
                .iter()
                .flat_map(|input| input.validation_results().to_vec())
                .collect();
            expect!(AcCombine002, combined(&inputs) == expected);
        }
    }
    let first = Result::combine2(
        &ValidatedResult::<i32>::failure(error(1)),
        &ValidatedResult::<i32>::failure(error(2)),
    );
    expect!(
        AcCombine002,
        first.is_failure() && first.validation_result() == Some(&error(1))
    );
}
