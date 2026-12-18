use saga_requirements::ids::AcComp004;

/// The time from the second rejection to the stock release, with retry. As in C#, it needs measurements in the
/// reference environment, which a test does not have.
#[test]
#[ignore = "pending: latency measurements in the reference environment"]
fn check() {
    panic!("{}", AcComp004::FAILURE);
}
