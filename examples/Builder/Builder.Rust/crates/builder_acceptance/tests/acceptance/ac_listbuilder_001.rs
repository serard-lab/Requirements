use builder::{ListBuilder, VisitedObjects};
use builder_acceptance::{Item, ItemBuilder, expect, named_item, wait};
use builder_requirements::ids::AcListbuilder001;

#[test]
fn check() {
    let (a, b) = (Item::new("a"), Item::new("b"));
    let mut builder = ListBuilder::<Item, ItemBuilder>::new();
    let returned: *const _ = builder.add_configured(|item| {
        item.with_name("c");
    });
    expect!(AcListbuilder001, std::ptr::eq(returned, &builder));
    let returned: *const _ = builder.add(a.clone());
    expect!(AcListbuilder001, std::ptr::eq(returned, &builder));
    let returned: *const _ = builder.add_builder(named_item("d"));
    expect!(AcListbuilder001, std::ptr::eq(returned, &builder));
    builder.add(b.clone());
    let built = wait(builder.build_async(&VisitedObjects::new(), None));
    expect!(
        AcListbuilder001,
        built.iter().map(Item::name).eq(["a", "b", "c", "d"])
    );
    expect!(AcListbuilder001, built[0] == a && built[1] == b);
    let empty = ListBuilder::<Item, ItemBuilder>::new();
    expect!(
        AcListbuilder001,
        wait(empty.build_async(&VisitedObjects::new(), None)).is_empty()
    );
}
