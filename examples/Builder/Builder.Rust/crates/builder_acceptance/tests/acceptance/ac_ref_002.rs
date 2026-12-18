use builder::Reference;
use builder_acceptance::{Sample, expect, panics_with, with_every_sample};
use builder_requirements::ids::AcRef002;

#[test]
fn check() {
    with_every_sample!(resolve_once);
}

fn resolve_once<T: Sample>() {
    let reference = Reference::<T>::new();
    let value = T::of(1);
    expect!(AcRef002, reference.resolve(value.clone()) == reference);
    expect!(
        AcRef002,
        reference.is_resolved() && reference.try_resolved() == Some(value.clone())
    );
    expect!(AcRef002, reference.resolved() == value);
    expect!(
        AcRef002,
        panics_with("Reference already resolved.", || {
            reference.resolve(T::of(2));
        })
    );
    expect!(AcRef002, reference.resolved() == value);
    // Rust has no null: resolve always takes an object, so C#'s ArgumentNullException has no case here.
}
