use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, length, with_every_sample};
use result_requirements::ids::AcBind005;

#[test]
fn check() {
    with_every_sample!(monad_laws[_]);
}

fn f<T: Sample>(x: T) -> ValidatedResult<String> {
    if length(&x) % 2 == 0 {
        ValidatedResult::success(format!("f{x}"))
    } else {
        ValidatedResult::failure(error(5))
    }
}

fn g(y: String) -> ValidatedResult<i32> {
    if y.len() > 3 {
        ValidatedResult::success(length(&y))
    } else {
        ValidatedResult::failure(error(6))
    }
}

fn typed_f<T: Sample>(x: T) -> TypedResult<String, String> {
    if length(&x) % 2 == 0 {
        TypedResult::success(format!("f{x}"))
    } else {
        TypedResult::failure("odd".into())
    }
}

fn typed_g(y: String) -> TypedResult<i32, String> {
    if y.len() > 3 {
        TypedResult::success(length(&y))
    } else {
        TypedResult::failure("short".into())
    }
}

fn monad_laws<T: Sample>() {
    for number in [1, 10, 100, 1000] {
        let value = T::of(number);
        expect!(
            AcBind005,
            ValidatedResult::success(value.clone()).bind(f::<T>) == f(value.clone())
        );
        expect!(
            AcBind005,
            TypedResult::<T, String>::success(value.clone()).bind(typed_f::<T>) == typed_f(value)
        );
    }
    for r in [
        ValidatedResult::success(T::of(1)),
        ValidatedResult::success(T::of(10)),
        ValidatedResult::failure(error(1)),
    ] {
        expect!(AcBind005, r.bind(ValidatedResult::success) == r);
        expect!(
            AcBind005,
            r.bind(f::<T>).bind(g) == r.bind(|x| f(x).bind(g))
        );
    }
    for r in [
        TypedResult::<T, String>::success(T::of(1)),
        TypedResult::success(T::of(10)),
        TypedResult::failure("e".into()),
    ] {
        expect!(AcBind005, r.bind(TypedResult::success) == r);
        expect!(
            AcBind005,
            r.bind(typed_f::<T>).bind(typed_g) == r.bind(|x| typed_f(x).bind(typed_g))
        );
    }
}
