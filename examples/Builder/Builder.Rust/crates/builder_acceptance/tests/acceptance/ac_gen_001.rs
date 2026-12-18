use builder::IReferenceBuilder;
use builder_acceptance::targets::{Product, ProductBuilder};
use builder_acceptance::{expect, wait};
use builder_requirements::ids::AcGen001;

#[test]
fn check() {
    let mut builder = ProductBuilder::new();
    let returned: *const _ = builder.with_name("Pen").with_price(3);
    expect!(AcGen001, std::ptr::eq(returned, &builder));
    let product = wait(builder.build_async(None, None))
        .value_or_throw()
        .resolved();
    expect!(
        AcGen001,
        product
            == Product {
                name: Some("Pen".to_string()),
                price: Some(3),
                tags: None,
                scores: None,
            }
    );
    let empty = wait(ProductBuilder::new().build_async(None, None))
        .value_or_throw()
        .resolved();
    expect!(AcGen001, empty.name.is_none() && empty.price.is_none());
}
