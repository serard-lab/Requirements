use builder::IReferenceBuilder;
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcBuild001;

#[test]
fn check() {
    let builder = ProbeBuilder::new();
    let built = wait(builder.build_async(None, None));
    expect!(
        AcBuild001,
        built.is_success()
            && built.value_or_throw().is_resolved()
            && built.value_or_throw().resolved() == "made"
    );
    expect!(AcBuild001, builder.calls() == ["validate", "instantiate"]);
}
