use builder::IReferenceBuilder;
use builder::result::{ValidatedResult, ValidationError};
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcValid002;

#[test]
fn check() {
    let builder = ProbeBuilder::new().with_validate(|| {
        ValidatedResult::failure(ValidationError::new("validate step failed", ["Source"]))
    });
    let built = wait(builder.build_async(None, None));
    let error = built.validation_result().expect("an error");
    expect!(
        AcValid002,
        built.is_failure() && error.error_message.as_deref() == Some("validate step failed")
    );
    expect!(
        AcValid002,
        error.member_names == ["Source"] && builder.instantiations() == 0
    );
}
