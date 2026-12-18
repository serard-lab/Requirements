use result::{TypedResult, ValidatedResult, ValidationError};
use result_acceptance::{Sample, count, error, expect, length, sample, wait, with_every_sample};
use result_requirements::ids::AcRecover002;

#[test]
fn check() {
    with_every_sample!(recover_asynchronously[_]);
}

fn recovery<T: Sample>(errors: Vec<ValidationError>) -> T {
    T::of(count(errors.len()) + 10)
}

fn typed_recovery<T: Sample>(error: String) -> T {
    T::of(length(&error) + 10)
}

fn recover_asynchronously<T: Sample>() {
    for input in [
        ValidatedResult::success(sample::<T>()),
        ValidatedResult::failure(error(1)),
    ] {
        expect!(
            AcRecover002,
            wait(input.recover_async(async |errors| recovery::<T>(errors)))
                == input.recover(recovery::<T>)
        );
    }
    for input in [
        TypedResult::<T, String>::success(sample()),
        TypedResult::failure("e".into()),
    ] {
        expect!(
            AcRecover002,
            wait(input.recover_async(async |error| typed_recovery::<T>(error)))
                == input.recover(typed_recovery::<T>)
        );
    }
}
