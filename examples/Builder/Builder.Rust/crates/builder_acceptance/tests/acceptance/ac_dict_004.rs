use builder::{NestedDictionaryBuilder, VisitedObjects};
use builder_acceptance::{Item, ItemBuilder, expect, panics_with, wait};
use builder_requirements::ids::AcDict004;

#[test]
fn check() {
    let mut builder = NestedDictionaryBuilder::<String, Item, ItemBuilder>::new();
    builder.with_configured("a".to_string(), ItemBuilder::invalid);
    expect!(
        AcDict004,
        panics_with("Cannot get value from a failed result.", || {
            wait(builder.build_async(&VisitedObjects::new(), None));
        })
    );
}
