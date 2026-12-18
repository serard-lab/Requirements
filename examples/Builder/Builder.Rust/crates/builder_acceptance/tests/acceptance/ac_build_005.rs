use builder::result::ValidatedResult;
use builder::{IReferenceBuilder, Reference};
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcBuild005;

#[test]
fn check() {
    let builder = ProbeBuilder::new().with_instantiate(|_, _, _, _| {
        Box::pin(async { ValidatedResult::success(Reference::unresolved()) })
    });
    let built = wait(builder.build_async(None, None));
    expect!(
        AcBuild005,
        built.is_failure()
            && built
                .validation_result()
                .and_then(|error| error.error_message.as_deref())
                == Some("Instantiate must return the provided reference or a resolved reference.")
    );
    expect!(AcBuild005, !builder.reference().is_resolved());
}
