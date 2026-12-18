use saga_acceptance::{ORDER, awaiting_payment, expect, pay, rejected};
use saga_requirements::ids::AcRetry001;

#[test]
fn check() {
    // The switch controls the retry feature, so its checks run only where it is on.
    let mut saga = awaiting_payment(true);
    let first = rejected(ORDER, "E7", 1);
    expect!(AcRetry001, saga.handle(&first) == pay(ORDER, 2));
    expect!(AcRetry001, saga.handle(&first).is_none());
}
