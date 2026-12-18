import pytest
from result import Result
from result_requirements.ids_g import AC_TRY_002
from samples import (
    KINDS,
    InvalidOperationError,
    ObjectDisposedError,
    Sample,
    expect_that,
)


@pytest.mark.rac(AC_TRY_002.id)
def test_ac_try_002() -> None:
    def check() -> None:
        raised = InvalidOperationError("boom")

        def fail() -> Sample:
            raise raised

        failure = Result.from_try(InvalidOperationError, fail)
        expect_that(AC_TRY_002, failure.is_failure and failure.error is raised)
        # A subclass of the expected error is expected too.
        subclass = ObjectDisposedError("gone")

        def dispose() -> Sample:
            raise subclass

        expect_that(
            AC_TRY_002,
            Result.from_try(InvalidOperationError, dispose).error is subclass,
        )

    for _ in KINDS:
        check()
