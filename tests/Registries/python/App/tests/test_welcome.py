from rac_sample_app import welcome


def test_uses_the_published_package() -> None:
    assert welcome("RaC") == "Hello, RaC!"
