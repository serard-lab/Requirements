use saga_acceptance::{ORDER, awaiting_payment, expect, pay, rejected, release};
use saga_requirements::ids::AcRetry002;

#[test]
fn check() {
    // The switch controls the retry feature, so its checks run only where it is on.
    let mut saga = awaiting_payment(true);
    expect!(
        AcRetry002,
        saga.handle(&rejected(ORDER, "E7", 1)) == pay(ORDER, 2)
    );
    expect!(AcRetry002, saga.handle(&rejected(ORDER, "E8", 1)).is_none());
    expect!(
        AcRetry002,
        saga.handle(&rejected(ORDER, "E9", 2)) == release(ORDER)
    );
    expect!(
        AcRetry002,
        saga.handle(&rejected(ORDER, "E10", 2)).is_none()
    );
}
