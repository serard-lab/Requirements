use builder::IReferenceBuilder;
use builder_acceptance::targets::PointBuilder;
use builder_acceptance::{expect, wait};
use builder_requirements::ids::AcGen006;

#[test]
fn check() {
    let point = wait(
        PointBuilder::new()
            .with_x(1)
            .with_y(2)
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    expect!(
        AcGen006,
        point.x == Some(1) && point.y == Some(2) && point.made_by_constructor()
    );
}
