import pytest
from result_requirements.ids_g import AC_ENSURE_001
from samples import Kind, error, every_kind, expect_that, ok, sample


@pytest.mark.rac(AC_ENSURE_001.id)
def test_ac_ensure_001() -> None:
    def check(t: Kind) -> None:
        success = ok(sample(t))
        expect_that(
            AC_ENSURE_001, success.ensure(lambda _: True, lambda: error(9)) == success
        )
        expect_that(
            AC_ENSURE_001,
            success.ensure_from_value(lambda _: True, lambda _: error(9)) == success,
        )

    for (t,) in every_kind(1):
        check(t)
