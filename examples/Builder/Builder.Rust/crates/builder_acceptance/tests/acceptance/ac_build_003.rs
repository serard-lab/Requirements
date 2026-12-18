use builder::{IReferenceBuilder, VisitedObjects};
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcBuild003;

#[test]
fn check() {
    let builder = ProbeBuilder::new();
    let reference = builder.reference();
    expect!(AcBuild003, !reference.is_resolved());
    let first = wait(builder.build_async(None, None));
    let visited = VisitedObjects::new();
    let second = wait(builder.build_async(Some(&visited), None));
    expect!(
        AcBuild003,
        first.value_or_throw() == reference && second.value_or_throw() == reference
    );
    expect!(
        AcBuild003,
        builder.validations() == 1 && builder.instantiations() == 1
    );
}
