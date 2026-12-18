use builder::{BuilderList, IReferenceBuilder};
use builder_acceptance::{Item, ItemBuilder, expect, wait};
use builder_requirements::ids::AcBuilderlist001;

#[test]
fn check() {
    let mut list = BuilderList::<Item, ItemBuilder>::new();
    let returned: *const _ = list
        .new_with_body(|builder| {
            builder.with_name("first");
        })
        .new_with_body(|builder| {
            builder.with_name("second");
        });
    expect!(AcBuilderlist001, std::ptr::eq(returned, &list));
    expect!(AcBuilderlist001, list.len() == 2);
    let built: Vec<String> = list
        .iter()
        .map(|builder| {
            wait(builder.build_async(None, None))
                .value_or_throw()
                .resolved()
                .name()
                .to_string()
        })
        .collect();
    expect!(AcBuilderlist001, built == ["first", "second"]);
}
