use builder::result::ValidatedResult;
use builder::{IReferenceBuilder, Reference};
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcBuild004;

#[test]
fn check() {
    let builder = ProbeBuilder::new().with_instantiate(|_, _, _, _| {
        Box::pin(async {
            ValidatedResult::success(Reference::resolved_to("from another reference".to_string()))
        })
    });
    let built = wait(builder.build_async(None, None));
    expect!(
        AcBuild004,
        built.is_success() && built.value_or_throw() == builder.reference()
    );
    expect!(
        AcBuild004,
        builder.reference().resolved() == "from another reference"
    );
}
