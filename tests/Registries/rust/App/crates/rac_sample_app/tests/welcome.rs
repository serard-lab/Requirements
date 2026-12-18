#[test]
fn uses_the_published_package() {
    assert_eq!(rac_sample_app::welcome("RaC"), "Hello, RaC!");
}
