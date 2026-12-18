use builder::IReferenceBuilder;
use builder_acceptance::targets::UpperLabelBuilder;
use builder_acceptance::{expect, wait};
use builder_requirements::ids::AcGen008;

#[test]
fn check() {
    // LabelBuilder has no `new`, as C#'s is abstract: `()` is not its hooks, which must make the label.
    let label = wait(
        UpperLabelBuilder::default()
            .with_text("hello")
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    expect!(AcGen008, label.text.as_deref() == Some("HELLO"));
}
