use builder::{BuildError, MemberName, ValidationResult};
use builder_acceptance::{InvalidOperation, Item, expect, messages, same};
use builder_requirements::ids::AcErrors002;

#[test]
fn check() {
    let name = MemberName::of::<Item>("Name");
    let size = MemberName::of::<Item>("Size");
    let validation = ValidationResult::new();
    validation.add_error(&name, "a");
    // Errors of any type. Rust has no null: C#'s list with a null error has no counterpart.
    validation.add_errors(
        &name,
        [
            BuildError::from("b"),
            Box::new(InvalidOperation("c".to_string())),
        ],
    );
    expect!(AcErrors002, !validation.is_success());
    let item = std::any::type_name::<Item>();
    let one = validation.to_validation_error();
    expect!(
        AcErrors002,
        one.error_message.as_deref() == Some("a; b; c")
            && one.member_names == [format!("{item}.Name")]
    );

    validation.add_error_pairs([(size, "d"), (name, "e")]);
    let both = validation.to_validation_error();
    expect!(
        AcErrors002,
        same(&messages(&both), &["a", "b", "c", "d", "e"])
    );
    expect!(
        AcErrors002,
        same(
            &both.member_names,
            &[format!("{item}.Name"), format!("{item}.Size")]
        )
    );
    // Each member keeps its messages in order.
    expect!(
        AcErrors002,
        both.error_message
            .as_deref()
            .is_some_and(|message| message.contains("a; b; c; e"))
    );
}
