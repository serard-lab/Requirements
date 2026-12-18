use builder::{ListBuilder, VisitedObjects};
use builder_acceptance::{Item, ItemBuilder, expect, panics_with, wait};
use builder_requirements::ids::AcListbuilder003;

#[test]
fn check() {
    let mut builder = ListBuilder::<Item, ItemBuilder>::new();
    builder.add_configured(|item| {
        item.invalid();
    });
    expect!(
        AcListbuilder003,
        panics_with("Cannot get value from a failed result.", || {
            wait(builder.build_async(&VisitedObjects::new(), None));
        })
    );
}
