use builder::IReferenceBuilder;
use builder_acceptance::targets::MoneyBuilder;
use builder_acceptance::{expect, wait};
use builder_requirements::ids::AcGen007;

#[test]
fn check() {
    let money = wait(
        MoneyBuilder::new()
            .with_amount(9.5)
            .with_currency("EUR")
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    expect!(
        AcGen007,
        money.amount == Some(9.5)
            && money.currency.as_deref() == Some("EUR")
            && money.made_by_factory()
    );
}
