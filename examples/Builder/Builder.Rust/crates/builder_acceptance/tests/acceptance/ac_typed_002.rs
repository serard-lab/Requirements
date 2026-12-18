use builder::IResultBuilder;
use builder::result::TypedResult;
use builder_acceptance::{TypedProbeBuilder, expect, wait};
use builder_requirements::ids::AcTyped002;

#[test]
fn check() {
    let builder = TypedProbeBuilder::new(&[]);
    let built = wait(builder.build_result_async(None));
    expect!(
        AcTyped002,
        built == TypedResult::success("typed".to_string()) && builder.instantiations() == 1
    );
}
