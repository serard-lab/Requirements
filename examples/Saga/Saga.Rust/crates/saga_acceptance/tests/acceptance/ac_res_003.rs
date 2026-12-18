use saga_acceptance::{ORDER, SCOPES, create, expect, pay, placed, reserve, reserved};
use saga_requirements::ids::AcRes003;

#[test]
fn check() {
    for retry in SCOPES {
        let mut saga = create(retry);
        expect!(
            AcRes003,
            saga.handle(&placed(ORDER, "E1")) == reserve(ORDER)
        );
        expect!(AcRes003, saga.handle(&reserved("O99", "E2")).is_none());
        expect!(
            AcRes003,
            saga.handle(&reserved(ORDER, "E3")) == pay(ORDER, 1)
        );
        expect!(AcRes003, saga.handle(&reserved(ORDER, "E4")).is_none());
    }
}
