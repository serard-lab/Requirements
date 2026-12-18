use builder::IReferenceBuilder;
use builder_acceptance::targets::StrictProductBuilder;
use builder_acceptance::{expect, messages, same, wait};
use builder_requirements::ids::AcGen004;

#[test]
fn check() {
    let built = wait(
        StrictProductBuilder::default()
            .with_price(-1)
            .build_async(None, None),
    );
    expect!(AcGen004, built.is_failure());
    let error = built.validation_result().expect("an error");
    expect!(
        AcGen004,
        same(
            &messages(error),
            &[
                "Name is required.",
                "Price is negative.",
                "Prices start at 0."
            ]
        )
    );
    // A member is named by the generated builder, whatever hooks validate it.
    let builder = "builder_acceptance::targets::ProductBuilder";
    expect!(
        AcGen004,
        same(
            &error.member_names,
            &[format!("{builder}.name"), format!("{builder}.price")]
        )
    );
    expect!(
        AcGen004,
        wait(
            StrictProductBuilder::default()
                .with_name("Pen")
                .with_price(0)
                .build_async(None, None)
        )
        .is_success()
    );
}
