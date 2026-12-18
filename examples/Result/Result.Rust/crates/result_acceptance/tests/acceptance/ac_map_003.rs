use result::{TypedResult, ValidatedResult};
use result_acceptance::{Sample, error, expect, length, sample, wait, with_every_sample};
use result_requirements::ids::AcMap003;

#[test]
fn check() {
    with_every_sample!(map_asynchronously [_ _]);
}

fn mapper<T: Sample, U: Sample>(value: T) -> U {
    U::of(length(&value))
}

fn map_asynchronously<T: Sample, U: Sample>() {
    for input in [
        ValidatedResult::success(sample::<T>()),
        ValidatedResult::failure(error(1)),
    ] {
        expect!(
            AcMap003,
            wait(input.map_async(async |value| mapper::<T, U>(value))) == input.map(mapper::<T, U>)
        );
    }
    for input in [
        TypedResult::<T, String>::success(sample()),
        TypedResult::failure("e".into()),
    ] {
        expect!(
            AcMap003,
            wait(input.map_async(async |value| mapper::<T, U>(value))) == input.map(mapper::<T, U>)
        );
    }
}
