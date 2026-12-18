use builder::{BuilderList, IReferenceBuilder};
use builder_acceptance::{Item, ItemBuilder, expect, wait};
use builder_requirements::ids::AcBuilderlist002;

#[test]
fn check() {
    let mut list = BuilderList::<Item, ItemBuilder>::new();
    list.new_with_body(|builder| {
        builder.with_name("a");
    })
    .new_with_body(|builder| {
        builder.with_name("b");
    });
    let references = list.as_reference_list();
    expect!(
        AcBuilderlist002,
        references.count() == 2 && !references.any()
    );
    expect!(
        AcBuilderlist002,
        list.iter()
            .all(|builder| references.contains_reference(&builder.reference()))
    );
    for builder in list.iter() {
        wait(builder.build_async(None, None));
    }
    expect!(
        AcBuilderlist002,
        references.select(|item| item.name().to_string()) == ["a", "b"]
    );
}
