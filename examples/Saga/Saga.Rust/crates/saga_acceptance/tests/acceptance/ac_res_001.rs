use saga_acceptance::{ORDER, SCOPES, create, expect, placed, reserve};
use saga_requirements::ids::AcRes001;

#[test]
fn check() {
    for retry in SCOPES {
        let mut saga = create(retry);
        let placed = placed(ORDER, "E1");
        expect!(AcRes001, saga.handle(&placed) == reserve(ORDER));
        expect!(AcRes001, saga.handle(&placed).is_none());
    }
}
