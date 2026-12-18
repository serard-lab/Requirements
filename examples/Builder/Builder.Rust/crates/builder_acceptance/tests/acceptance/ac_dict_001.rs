use builder::DictionaryBuilder;
use builder_acceptance::expect;
use builder_requirements::ids::AcDict001;

#[test]
fn check() {
    expect!(
        AcDict001,
        DictionaryBuilder::<String, i32>::new().build().is_empty()
    );
    let mut builder = DictionaryBuilder::new();
    let returned: *const _ = builder
        .with("a".to_string(), 1)
        .with("b".to_string(), 2)
        .with("a".to_string(), 3);
    expect!(AcDict001, std::ptr::eq(returned, &builder));
    let built = builder.build();
    expect!(
        AcDict001,
        built.len() == 2 && built["a"] == 3 && built["b"] == 2
    );
}
