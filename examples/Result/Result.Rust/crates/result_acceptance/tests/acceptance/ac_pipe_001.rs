use std::cell::RefCell;
use std::rc::Rc;

use result::{PendingValidatedResult, ValidatedResult, ValidationError};
use result_acceptance::{Sample, Seen, count, error, expect, length, wait, with_every_sample};
use result_requirements::ids::AcPipe001;

#[test]
fn check() {
    with_every_sample!(continue_validated_tasks[_]);
}

fn continue_validated_tasks<T: Sample>() {
    let mapper = |value: T| length(&value);
    let binder = |value: T| {
        if length(&value) > 2 {
            ValidatedResult::success(1)
        } else {
            ValidatedResult::failure(error(3))
        }
    };
    let recovery = |errors: Vec<ValidationError>| T::of(count(errors.len()) + 10);
    for input in [
        ValidatedResult::success(T::of(1)),
        ValidatedResult::success(T::of(1000)),
        ValidatedResult::failure(error(1)),
    ] {
        let pending = || {
            let input = input.clone();
            PendingValidatedResult::new(async move { input })
        };
        expect!(
            AcPipe001,
            wait(pending().map_async(mapper)) == input.map(mapper)
        );
        expect!(
            AcPipe001,
            wait(pending().map_await_async(async move |value| mapper(value))) == input.map(mapper)
        );
        expect!(
            AcPipe001,
            wait(pending().bind_async(binder)) == input.bind(binder)
        );
        expect!(
            AcPipe001,
            wait(pending().bind_await_async(async move |value| binder(value)))
                == input.bind(binder)
        );
        expect!(
            AcPipe001,
            wait(pending().then_async(binder)) == input.bind(binder)
        );
        expect!(
            AcPipe001,
            wait(pending().recover_async(recovery)) == input.recover(recovery)
        );

        let mut sync = Vec::new();
        let expected = input
            .tap(|v| sync.push(Seen::Value(v)))
            .tap_error(|errors| sync.push(Seen::Error(errors.len())));
        let seen = Rc::new(RefCell::new(Vec::new()));
        let (values, errors) = (Rc::clone(&seen), Rc::clone(&seen));
        let actual = wait(
            pending()
                .tap_async(move |v| values.borrow_mut().push(Seen::Value(v)))
                .tap_error_async(move |e| errors.borrow_mut().push(Seen::Error(e.len()))),
        );
        expect!(AcPipe001, actual == expected && *seen.borrow() == sync);

        let matched =
            wait(pending().match_async(|v| format!("ok {v}"), |e| format!("failed {}", e.len())));
        expect!(
            AcPipe001,
            matched == input.r#match(|v| format!("ok {v}"), |e| format!("failed {}", e.len()))
        );
    }
}
