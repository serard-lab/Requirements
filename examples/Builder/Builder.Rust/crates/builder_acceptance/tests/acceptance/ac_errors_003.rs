use builder::{BuildError, MemberName, ValidationResult};
use builder_acceptance::expect;
use builder_requirements::ids::AcErrors003;

#[test]
fn check() {
    // C# rejects a missing error, list of errors or list of pairs. Rust has no null: the methods take values, so a
    // missing one does not compile. What remains is that giving no errors adds none.
    let validation = ValidationResult::new();
    validation.add_error_pairs(Vec::<(MemberName, BuildError)>::new());
    expect!(AcErrors003, validation.is_success());
}
