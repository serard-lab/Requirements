use std::sync::Arc;

use builder::{NestedDictionaryBuilder, ReferenceNotResolvedException, VisitedObjects};
use builder_acceptance::{Item, ItemBuilder, expect, named_item, panics_with_a, wait};
use builder_requirements::ids::AcDict003;

#[test]
fn check() {
    let shared = Arc::new(named_item("shared"));
    let mut builder = NestedDictionaryBuilder::<String, Item, ItemBuilder>::new();
    builder
        .with_builder("a".to_string(), Arc::clone(&shared))
        .with_builder("b".to_string(), Arc::clone(&shared));
    let built = wait(builder.build_async(&VisitedObjects::new(), None));
    expect!(
        AcDict003,
        built["a"] == built["b"] && shared.instantiations() == 1
    );
    // The value builders see the visited objects of the parent: one that the parent visited is not built again.
    let visited = VisitedObjects::new();
    let pending = Arc::new(ItemBuilder::new());
    visited.is_visited(Some(pending.as_ref()), pending.as_ref());
    let mut nested = NestedDictionaryBuilder::<String, Item, ItemBuilder>::new();
    nested.with_builder("a".to_string(), pending);
    expect!(
        AcDict003,
        panics_with_a::<ReferenceNotResolvedException>(|| {
            wait(nested.build_async(&visited, None));
        })
    );
}
