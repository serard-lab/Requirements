use std::sync::Arc;

use builder::{ListBuilder, ReferenceNotResolvedException, VisitedObjects};
use builder_acceptance::{Item, ItemBuilder, expect, named_item, panics_with_a, wait};
use builder_requirements::ids::AcListbuilder002;

#[test]
fn check() {
    let shared = Arc::new(named_item("shared"));
    let mut builder = ListBuilder::<Item, ItemBuilder>::new();
    builder
        .add_builder(Arc::clone(&shared))
        .add_builder(Arc::clone(&shared));
    let built = wait(builder.build_async(&VisitedObjects::new(), None));
    expect!(
        AcListbuilder002,
        built.len() == 2 && built[0] == built[1] && shared.instantiations() == 1
    );
    let visited = VisitedObjects::new();
    let pending = Arc::new(ItemBuilder::new());
    visited.is_visited(Some(pending.as_ref()), pending.as_ref());
    let mut nested = ListBuilder::<Item, ItemBuilder>::new();
    nested.add_builder(pending);
    expect!(
        AcListbuilder002,
        panics_with_a::<ReferenceNotResolvedException>(|| {
            wait(nested.build_async(&visited, None));
        })
    );
}
