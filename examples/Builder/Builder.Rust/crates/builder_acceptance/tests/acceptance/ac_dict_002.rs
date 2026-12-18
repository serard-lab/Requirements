use builder::{NestedDictionaryBuilder, VisitedObjects};
use builder_acceptance::{Item, ItemBuilder, expect, named_item, wait};
use builder_requirements::ids::AcDict002;

#[test]
fn check() {
    let direct = Item::new("direct");
    let mut builder = NestedDictionaryBuilder::<String, Item, ItemBuilder>::new();
    let returned: *const _ = builder.with("value".to_string(), direct.clone());
    expect!(AcDict002, std::ptr::eq(returned, &builder));
    let returned: *const _ = builder.with_configured("configured".to_string(), |item| {
        item.with_name("configured")
    });
    expect!(AcDict002, std::ptr::eq(returned, &builder));
    let returned: *const _ = builder.with_builder("builder".to_string(), named_item("builder"));
    expect!(AcDict002, std::ptr::eq(returned, &builder));
    let built = wait(builder.build_async(&VisitedObjects::new(), None));
    expect!(AcDict002, built.len() == 3 && built["value"] == direct);
    expect!(
        AcDict002,
        built["configured"].name() == "configured" && built["builder"].name() == "builder"
    );
    let empty = NestedDictionaryBuilder::<String, Item, ItemBuilder>::new();
    expect!(
        AcDict002,
        wait(empty.build_async(&VisitedObjects::new(), None)).is_empty()
    );

    // The last entry of a key wins, whatever its kind.
    let mut overridden = NestedDictionaryBuilder::<String, Item, ItemBuilder>::new();
    overridden
        .with_configured("a".to_string(), |item| item.with_name("built"))
        .with("a".to_string(), direct.clone())
        .with("b".to_string(), direct.clone())
        .with_configured("b".to_string(), |item| item.with_name("built"))
        .with("c".to_string(), direct.clone())
        .with_builder("c".to_string(), named_item("builder"));
    let overridden = wait(overridden.build_async(&VisitedObjects::new(), None));
    expect!(
        AcDict002,
        overridden["a"] == direct
            && overridden["b"].name() == "built"
            && overridden["c"].name() == "builder"
    );
}
