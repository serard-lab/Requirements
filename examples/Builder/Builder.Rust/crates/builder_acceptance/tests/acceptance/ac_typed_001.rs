use builder::IResultBuilder;
use builder_acceptance::{InvalidOperation, TypedProbeBuilder, expect, wait};
use builder_requirements::ids::AcTyped001;

#[test]
fn check() {
    let builder = TypedProbeBuilder::new(&["invalid", "still invalid"]);
    let built = wait(builder.build_result_async(None));
    expect!(
        AcTyped001,
        built.is_failure()
            && built.error() == Some(&InvalidOperation("invalid; still invalid".to_string()))
            && builder.instantiations() == 0
    );
}
