use std::cell::RefCell;
use std::rc::Rc;

use result::{PendingTypedResult, TypedResult};
use result_acceptance::{Sample, Seen, expect, length, wait, with_every_sample};
use result_requirements::ids::AcPipe002;

#[test]
fn check() {
    with_every_sample!(continue_typed_tasks[_]);
}

fn continue_typed_tasks<T: Sample>() {
    let mapper = |value: T| length(&value);
    let binder = |value: T| {
        if length(&value) > 2 {
            TypedResult::success(1)
        } else {
            TypedResult::failure("short".to_string())
        }
    };
    let recovery = |error: String| T::of(length(&error) + 10);
    for input in [
        TypedResult::<T, String>::success(T::of(1)),
        TypedResult::success(T::of(1000)),
        TypedResult::failure("e".into()),
    ] {
        let pending = || {
            let input = input.clone();
            PendingTypedResult::new(async move { input })
        };
        expect!(
            AcPipe002,
            wait(pending().map_async(mapper)) == input.map(mapper)
        );
        expect!(
            AcPipe002,
            wait(pending().map_await_async(async move |value| mapper(value))) == input.map(mapper)
        );
        expect!(
            AcPipe002,
            wait(pending().bind_async(binder)) == input.bind(binder)
        );
        expect!(
            AcPipe002,
            wait(pending().bind_await_async(async move |value| binder(value)))
                == input.bind(binder)
        );
        expect!(
            AcPipe002,
            wait(pending().then_async(binder)) == input.bind(binder)
        );
        expect!(
            AcPipe002,
            wait(pending().recover_async(recovery)) == input.recover(recovery)
        );

        let mut sync = Vec::new();
        let expected = input
            .tap(|v| sync.push(Seen::Value(v)))
            .tap_error(|e| sync.push(Seen::Error(e)));
        let seen = Rc::new(RefCell::new(Vec::new()));
        let (values, errors) = (Rc::clone(&seen), Rc::clone(&seen));
        let actual = wait(
            pending()
                .tap_async(move |v| values.borrow_mut().push(Seen::Value(v)))
                .tap_error_async(move |e| errors.borrow_mut().push(Seen::Error(e))),
        );
        expect!(AcPipe002, actual == expected && *seen.borrow() == sync);

        let matched = wait(pending().match_async(|v| format!("ok {v}"), |e| format!("failed {e}")));
        expect!(
            AcPipe002,
            matched == input.r#match(|v| format!("ok {v}"), |e| format!("failed {e}"))
        );
    }
}
