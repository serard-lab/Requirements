use saga_requirements::ids::AcComp005;

/// The release survives a crash after its commit. As in C#, it needs a durable stock store, a restart and a broker
/// that delivers again.
#[test]
#[ignore = "pending: a durable stock store, restart and broker redelivery harness"]
fn check() {
    panic!("{}", AcComp005::FAILURE);
}
