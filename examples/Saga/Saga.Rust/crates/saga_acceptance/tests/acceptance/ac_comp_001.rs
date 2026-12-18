use saga_acceptance::{ORDER, awaiting_payment, cancelled, expect, rejected, release, released};
use saga_requirements::ids::AcComp001;

#[test]
fn check() {
    // Without retry only, as C#'s IWhenDisabled<RetrySwitch>.
    let mut saga = awaiting_payment(false);
    let last = rejected(ORDER, "E7", 1);
    expect!(AcComp001, saga.handle(&last) == release(ORDER));
    expect!(AcComp001, saga.handle(&last).is_none());
    expect!(AcComp001, saga.handle(&released(ORDER)) == cancelled(ORDER));
    expect!(AcComp001, saga.handle(&released(ORDER)).is_none());
}
