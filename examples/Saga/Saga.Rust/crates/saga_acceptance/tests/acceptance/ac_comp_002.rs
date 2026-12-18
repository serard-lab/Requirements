use saga_acceptance::{
    ORDER, awaiting_payment, cancelled, expect, pay, rejected, release, released,
};
use saga_requirements::ids::AcComp002;

#[test]
fn check() {
    // With retry only, as C#'s IWhenEnabled<RetrySwitch>.
    let mut saga = awaiting_payment(true);
    expect!(
        AcComp002,
        saga.handle(&rejected(ORDER, "E7", 1)) == pay(ORDER, 2)
    );
    let last = rejected(ORDER, "E8", 2);
    expect!(AcComp002, saga.handle(&last) == release(ORDER));
    expect!(AcComp002, saga.handle(&last).is_none());
    expect!(AcComp002, saga.handle(&released(ORDER)) == cancelled(ORDER));
    expect!(AcComp002, saga.handle(&released(ORDER)).is_none());
}
