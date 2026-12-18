use std::cell::RefCell;
use std::rc::Rc;

use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, Seen, error, expect, sample, wait, with_every_sample};
use result_requirements::ids::AcTap003;

#[test]
fn check() {
    with_every_sample!(observe_asynchronously[_]);
}

fn observe_asynchronously<T: Sample>() {
    for input in [
        ValidatedResult::success(sample::<T>()),
        ValidatedResult::failure(error(1)),
    ] {
        let mut sync = Vec::new();
        let expected = input
            .tap(|v| sync.push(Seen::Value(v)))
            .tap_error(|errors| sync.push(Seen::Error(errors.len())));
        let seen = Rc::new(RefCell::new(Vec::new()));
        let (values, errors) = (Rc::clone(&seen), Rc::clone(&seen));
        let tapped = wait(input.tap_async(async move |v| values.borrow_mut().push(Seen::Value(v))));
        let actual = wait(
            tapped.tap_error_async(async move |e| errors.borrow_mut().push(Seen::Error(e.len()))),
        );
        expect!(AcTap003, actual == expected && *seen.borrow() == sync);
    }
    for input in [
        TypedResult::<T, String>::success(sample()),
        TypedResult::failure("e".into()),
    ] {
        let mut sync = Vec::new();
        let expected = input
            .tap(|v| sync.push(Seen::Value(v)))
            .tap_error(|e| sync.push(Seen::Error(e)));
        let seen = Rc::new(RefCell::new(Vec::new()));
        let (values, errors) = (Rc::clone(&seen), Rc::clone(&seen));
        let tapped = wait(input.tap_async(async move |v| values.borrow_mut().push(Seen::Value(v))));
        let actual =
            wait(tapped.tap_error_async(async move |e| errors.borrow_mut().push(Seen::Error(e))));
        expect!(AcTap003, actual == expected && *seen.borrow() == sync);
    }
}
