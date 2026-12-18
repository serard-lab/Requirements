import pytest
from result import Result
from result_requirements.ids_g import AC_TRY_003
from samples import (
    KINDS,
    ArgumentError,
    InvalidOperationError,
    Sample,
    expect_that,
    thrown,
)


@pytest.mark.rac(AC_TRY_003.id)
def test_ac_try_003() -> None:
    def check() -> None:
        other = ArgumentError("unexpected")

        def fail() -> Sample:
            raise other

        expect_that(
            AC_TRY_003,
            thrown(lambda: Result.from_try(InvalidOperationError, fail)) is other,
        )

    for _ in KINDS:
        check()
