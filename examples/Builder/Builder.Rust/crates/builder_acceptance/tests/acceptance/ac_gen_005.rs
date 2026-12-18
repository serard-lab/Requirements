use builder::IReferenceBuilder;
use builder_acceptance::targets::StrictProductBuilder;
use builder_acceptance::{expect, messages, same, wait};
use builder_requirements::ids::AcGen005;

#[test]
fn check() {
    let built = wait(
        StrictProductBuilder::default()
            .with_name("Pen")
            .with_tag("a")
            .with_tag("")
            .with_tag("b")
            .with_tag("")
            .build_async(None, None),
    );
    let builder = "builder_acceptance::targets::ProductBuilder";
    let error = built.validation_result().expect("an error");
    expect!(
        AcGen005,
        built.is_failure()
            && same(
                &error.member_names,
                &[format!("{builder}.tags[1]"), format!("{builder}.tags[3]")]
            )
    );
    expect!(
        AcGen005,
        same(&messages(error), &["Tag 1 is empty.", "Tag 3 is empty."])
    );
}
