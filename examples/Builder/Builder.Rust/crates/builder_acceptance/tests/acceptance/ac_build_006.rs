use builder::IReferenceBuilder;
use builder::result::{ValidatedResult, ValidationError};
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcBuild006;

#[test]
fn check() {
    let builder = ProbeBuilder::new().with_instantiate(|_, _, _, _| {
        Box::pin(async {
            ValidatedResult::failure(ValidationError::new("instantiate failed", ["Name"]))
        })
    });
    let built = wait(builder.build_async(None, None));
    let error = built.validation_result().expect("an error");
    expect!(
        AcBuild006,
        built.is_failure()
            && error.error_message.as_deref() == Some("instantiate failed")
            && error.member_names == ["Name"]
    );
    expect!(AcBuild006, !builder.reference().is_resolved());
}
