use builder::ValidationResult;
use builder_acceptance::expect;
use builder_requirements::ids::AcErrors001;

#[test]
fn check() {
    let validation = ValidationResult::new();
    expect!(AcErrors001, validation.is_success());
    let error = validation.to_validation_error();
    expect!(
        AcErrors001,
        error.error_message.as_deref() == Some("Validation failed.")
            && error.member_names.is_empty()
    );
}
