use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, length, sample, with_every_sample};
use result_requirements::ids::AcMap004;

#[test]
fn check() {
    with_every_sample!(functor_laws [_ _ _]);
}

fn functor_laws<T: Sample, U: Sample, V: Sample>() {
    let f = |x: T| U::of(length(&x) + 1);
    let g = |y: U| V::of(length(&y) + 2);
    for r in [
        ValidatedResult::success(sample::<T>()),
        ValidatedResult::failure(error(1)),
    ] {
        expect!(AcMap004, r.map(|x| x) == r);
        expect!(AcMap004, r.map(f).map(g) == r.map(|x| g(f(x))));
    }
    for r in [
        TypedResult::<T, String>::success(sample()),
        TypedResult::failure("e".into()),
    ] {
        expect!(AcMap004, r.map(|x| x) == r);
        expect!(AcMap004, r.map(f).map(g) == r.map(|x| g(f(x))));
    }
}
