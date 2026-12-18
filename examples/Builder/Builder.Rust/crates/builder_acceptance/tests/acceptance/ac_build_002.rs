use builder::IReferenceBuilder;
use builder_acceptance::{ProbeBuilder, expect, join_all, wait};
use builder_requirements::ids::AcBuild002;

#[test]
fn check() {
    let builder = ProbeBuilder::new();
    let builds = wait(join_all((0..20).map(|_| builder.build_async(None, None))));
    expect!(AcBuild002, builds.iter().all(|built| built.is_success()));
    let first = builds[0].value_or_throw();
    expect!(
        AcBuild002,
        builds.iter().all(|built| built.value_or_throw() == first)
    );
    expect!(
        AcBuild002,
        builder.instantiations() == 1 && first.resolved() == "made"
    );
}
