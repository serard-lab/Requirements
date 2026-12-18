use builder::Reference;
use builder_acceptance::{Sample, expect, panics_with, with_every_sample};
use builder_requirements::ids::AcRef003;

#[test]
fn check() {
    with_every_sample!(start_resolved);
}

fn start_resolved<T: Sample>() {
    let value = T::of(42);
    for reference in [
        Reference::with_reference(value.clone()),
        Reference::resolved_to(value.clone()),
    ] {
        expect!(
            AcRef003,
            reference.is_resolved() && reference.resolved() == value
        );
        expect!(
            AcRef003,
            panics_with("Reference already resolved.", || {
                reference.resolve(value.clone());
            })
        );
    }
}
