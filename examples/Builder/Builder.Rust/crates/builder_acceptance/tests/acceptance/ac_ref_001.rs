use builder::{Reference, ReferenceNotResolvedException};
use builder_acceptance::{Sample, expect, thrown, with_every_sample};
use builder_requirements::ids::AcRef001;

#[test]
fn check() {
    with_every_sample!(start_unresolved);
}

fn start_unresolved<T: Sample>() {
    for reference in [Reference::<T>::new(), Reference::<T>::unresolved()] {
        expect!(AcRef001, !reference.is_resolved());
        expect!(AcRef001, reference.try_resolved().is_none());
        let payload = thrown(|| {
            reference.resolved();
        })
        .expect("a panic");
        expect!(
            AcRef001,
            payload
                .downcast_ref::<ReferenceNotResolvedException>()
                .is_some_and(|error| error.to_string() == "Reference not resolved.")
        );
    }
    expect!(
        AcRef001,
        Reference::<T>::unresolved() != Reference::<T>::unresolved()
    );
}
