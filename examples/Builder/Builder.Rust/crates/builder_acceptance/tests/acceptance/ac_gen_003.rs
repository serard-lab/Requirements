use builder::IReferenceBuilder;
use builder_acceptance::targets::{OrderBuilder, OrderLine};
use builder_acceptance::{expect, wait};
use builder_requirements::ids::AcGen003;

#[test]
fn check() {
    let given = OrderLine {
        sku: Some("GIVEN".to_string()),
        quantity: Some(5),
    };
    let order = wait(
        OrderBuilder::new()
            .with_line_configured(|line| {
                line.with_sku("A").with_quantity(1);
            })
            .with_line(given.clone())
            .with_extra("gift", |line| {
                line.with_sku("G");
            })
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    // The given lines come before the built ones.
    let lines = order.lines.expect("lines");
    expect!(
        AcGen003,
        lines
            .iter()
            .map(|line| line.sku.as_deref())
            .eq([Some("GIVEN"), Some("A")])
            && lines[0] == given
    );
    let extras = order.extras.expect("extras");
    expect!(
        AcGen003,
        extras.len() == 1 && extras["gift"].sku.as_deref() == Some("G")
    );

    // A bulk configuration replaces the lines added before it.
    let replaced = wait(
        OrderBuilder::new()
            .with_line_configured(|line| {
                line.with_sku("dropped");
            })
            .with_lines_configured(|lines| {
                lines
                    .add_configured(|line| {
                        line.with_sku("X");
                    })
                    .add(OrderLine {
                        sku: Some("Y".to_string()),
                        quantity: None,
                    });
            })
            .with_extras_configured(|extras| {
                extras.with(
                    "k".to_string(),
                    OrderLine {
                        sku: Some("K".to_string()),
                        quantity: None,
                    },
                );
            })
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    let lines = replaced.lines.expect("lines");
    let extras = replaced.extras.expect("extras");
    expect!(
        AcGen003,
        lines
            .iter()
            .map(|line| line.sku.as_deref())
            .eq([Some("Y"), Some("X")])
            && extras["k"].sku.as_deref() == Some("K")
    );

    let lines = vec![given];
    let order = wait(
        OrderBuilder::new()
            .with_lines(lines.clone())
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    expect!(AcGen003, order.lines == Some(lines));
}
