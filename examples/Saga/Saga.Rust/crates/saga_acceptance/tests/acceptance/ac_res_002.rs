use saga_acceptance::{ORDER, SCOPES, create, expect, pay, placed, reserved};
use saga_requirements::ids::AcRes002;

#[test]
fn check() {
    for retry in SCOPES {
        let mut saga = create(retry);
        saga.handle(&placed(ORDER, "E1"));
        let reserved = reserved(ORDER, "E2");
        expect!(AcRes002, saga.handle(&reserved) == pay(ORDER, 1));
        expect!(AcRes002, saga.handle(&reserved).is_none());
    }
}
