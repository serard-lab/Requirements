use std::cell::Cell;
use std::rc::Rc;

use builder::result::ValidatedResult;
use builder::{IReferenceBuilder, ValidationResult};
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcValid003;

#[test]
fn check() {
    let valid = Rc::new(Cell::new(false));
    let flag = Rc::clone(&valid);
    let builder = ProbeBuilder::new().with_validate(move || {
        if flag.get() {
            ValidatedResult::success(ValidationResult::new())
        } else {
            ProbeBuilder::invalid(&["not yet"])
        }
    });
    expect!(
        AcValid003,
        wait(builder.build_async(None, None)).is_failure()
    );
    valid.set(true);
    let built = wait(builder.build_async(None, None));
    expect!(
        AcValid003,
        built.is_success() && built.value_or_throw().resolved() == "made"
    );
    expect!(
        AcValid003,
        builder.validations() == 2 && builder.instantiations() == 1
    );
}
