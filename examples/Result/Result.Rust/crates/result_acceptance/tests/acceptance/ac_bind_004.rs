use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, length, wait, with_every_sample};
use result_requirements::ids::AcBind004;

#[test]
fn check() {
    with_every_sample!(bind_asynchronously[_]);
}

fn binder<T: Sample>(value: T) -> ValidatedResult<i32> {
    if length(&value) > 2 {
        ValidatedResult::success(length(&value))
    } else {
        ValidatedResult::failure(error(3))
    }
}

fn typed_binder<T: Sample>(value: T) -> TypedResult<i32, String> {
    if length(&value) > 2 {
        TypedResult::success(length(&value))
    } else {
        TypedResult::failure("short".into())
    }
}

fn inputs<T: Sample>() -> [ValidatedResult<T>; 3] {
    [
        ValidatedResult::success(T::of(1)),
        ValidatedResult::success(T::of(1000)),
        ValidatedResult::failure(error(1)),
    ]
}

fn typed_inputs<T: Sample>() -> [TypedResult<T, String>; 3] {
    [
        TypedResult::success(T::of(1)),
        TypedResult::success(T::of(1000)),
        TypedResult::failure("e".into()),
    ]
}

fn bind_asynchronously<T: Sample>() {
    for input in inputs::<T>() {
        expect!(
            AcBind004,
            wait(input.bind_async(async |value| binder::<T>(value))) == input.bind(binder::<T>)
        );
    }
    for input in typed_inputs::<T>() {
        expect!(
            AcBind004,
            wait(input.bind_async(async |value| typed_binder::<T>(value)))
                == input.bind(typed_binder::<T>)
        );
    }
}
