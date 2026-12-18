use builder::result::ValidatedResult;
use builder::{MemberName, ValidationResult};
use builder_acceptance::{InvalidOperation, Item, TypedProbeBuilder, expect};
use builder_requirements::ids::AcTyped003;

#[test]
fn check() {
    let validation = ValidationResult::new();
    validation.add_error(&MemberName::of::<Item>("Name"), "invalid");
    let exception =
        TypedProbeBuilder::new(&[]).untyped_exception(&ValidatedResult::success(validation));
    expect!(
        AcTyped003,
        exception.downcast_ref::<InvalidOperation>()
            == Some(&InvalidOperation("invalid".to_string()))
    );
}
