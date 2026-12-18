use builder::{BuildError, MemberName, ValidationResult};
use builder_acceptance::{Item, expect};
use builder_requirements::ids::AcErrors004;

#[test]
fn check() {
    let validation = ValidationResult::new();
    validation.add_errors(&MemberName::of::<Item>("Name"), Vec::<BuildError>::new());
    expect!(AcErrors004, !validation.is_success());
    let error = validation.to_validation_error();
    expect!(
        AcErrors004,
        error.error_message.as_deref() == Some("Validation failed.")
            && error.member_names == [format!("{}.Name", std::any::type_name::<Item>())]
    );
}
