use result::{Result, ValidatedResult};
use result_acceptance::expect;
use result_requirements::ids::AcCombine001;

fn s(value: i32) -> ValidatedResult<i32> {
    ValidatedResult::success(value)
}

#[test]
fn check() {
    let pair = Result::combine2(&s(1), &ValidatedResult::success("two".to_string()));
    expect!(
        AcCombine001,
        pair.is_success() && pair.value() == Some(&(1, "two".to_string()))
    );
    expect!(
        AcCombine001,
        Result::combine3(&s(1), &s(2), &s(3)).value() == Some(&(1, 2, 3))
    );
    expect!(
        AcCombine001,
        Result::combine4(&s(1), &s(2), &s(3), &s(4)).value() == Some(&(1, 2, 3, 4))
    );
    expect!(
        AcCombine001,
        Result::combine5(&s(1), &s(2), &s(3), &s(4), &s(5)).value() == Some(&(1, 2, 3, 4, 5))
    );
    expect!(
        AcCombine001,
        Result::combine6(&s(1), &s(2), &s(3), &s(4), &s(5), &s(6)).value()
            == Some(&(1, 2, 3, 4, 5, 6))
    );
    expect!(
        AcCombine001,
        Result::combine7(&s(1), &s(2), &s(3), &s(4), &s(5), &s(6), &s(7)).value()
            == Some(&(1, 2, 3, 4, 5, 6, 7))
    );
}
