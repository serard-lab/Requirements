use builder::IReferenceBuilder;
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcValid001;

#[test]
fn check() {
    let builder =
        ProbeBuilder::new().with_validate(|| ProbeBuilder::invalid(&["too short", "not a word"]));
    let built = wait(builder.build_async(None, None));
    expect!(
        AcValid001,
        built.is_failure() && builder.instantiations() == 0 && !builder.reference().is_resolved()
    );
    // The messages of one member keep their order. A member is named by the full name of its type.
    let error = built.validation_result().expect("an error");
    expect!(
        AcValid001,
        error.error_message.as_deref() == Some("too short; not a word")
    );
    expect!(
        AcValid001,
        error.member_names == [format!("{}.Name", std::any::type_name::<ProbeBuilder>())]
    );
}
