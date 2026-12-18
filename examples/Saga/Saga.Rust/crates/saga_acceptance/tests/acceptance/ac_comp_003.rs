use saga_requirements::ids::AcComp003;

/// The time from the first rejection to the stock release, without retry. As in C#, it needs measurements in the
/// reference environment, which a test does not have.
#[test]
#[ignore = "pending: latency measurements in the reference environment"]
fn check() {
    panic!("{}", AcComp003::FAILURE);
}
