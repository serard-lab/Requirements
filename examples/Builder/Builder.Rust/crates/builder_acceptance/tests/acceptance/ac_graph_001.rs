use std::cell::RefCell;
use std::rc::Rc;

use builder::result::ValidatedResult;
use builder::{IReferenceBuilder, Reference};
use builder_acceptance::{ProbeBuilder, expect, wait};
use builder_requirements::ids::AcGraph001;

#[test]
fn check() {
    let nested: Rc<RefCell<Option<ValidatedResult<Reference<String>>>>> = Rc::default();
    let seen = Rc::clone(&nested);
    let builder =
        ProbeBuilder::new().with_instantiate(move |builder, reference, visited, token| {
            let seen = Rc::clone(&seen);
            Box::pin(async move {
                *seen.borrow_mut() = Some(builder.build_async(Some(visited), token).await);
                ValidatedResult::success(reference.resolve("recursive".to_string()))
            })
        });
    let built = wait(builder.build_async(None, None));
    // The nested build met the builder in the visited objects: it returned the reference before its resolution.
    let nested = nested.borrow().clone().expect("a nested build");
    expect!(
        AcGraph001,
        nested.is_success() && nested.value_or_throw() == builder.reference()
    );
    expect!(
        AcGraph001,
        built.value_or_throw().resolved() == "recursive" && builder.instantiations() == 1
    );
}
