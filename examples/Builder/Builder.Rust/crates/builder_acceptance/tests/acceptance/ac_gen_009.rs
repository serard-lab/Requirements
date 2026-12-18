use builder::IResultBuilder;
use builder_acceptance::targets::StrictAccountBuilder;
use builder_acceptance::{InvalidOperation, expect, wait};
use builder_requirements::ids::AcGen009;

#[test]
fn check() {
    let failed = wait(StrictAccountBuilder::default().build_result_async(None));
    expect!(
        AcGen009,
        failed.is_failure()
            && failed.error() == Some(&InvalidOperation("Owner is required.".to_string()))
    );
    let built = wait(
        StrictAccountBuilder::default()
            .with_owner("Ada")
            .build_result_async(None),
    );
    expect!(
        AcGen009,
        built.is_success() && built.value_or_throw().owner.as_deref() == Some("Ada")
    );
}
