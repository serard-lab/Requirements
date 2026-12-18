import pytest
from result_requirements.ids_g import AC_ENSURE_003
from samples import KINDS, Sample, error, expect_that, failed


@pytest.mark.rac(AC_ENSURE_003.id)
def test_ac_ensure_003() -> None:
    def check() -> None:
        calls: list[Sample] = []

        def predicate(value: Sample) -> bool:
            calls.append(value)
            return False

        failure = failed()
        expect_that(
            AC_ENSURE_003, failure.ensure(predicate, lambda: error(9)) == failure
        )
        expect_that(
            AC_ENSURE_003,
            failure.ensure_from_value(predicate, lambda _: error(9)) == failure,
        )
        expect_that(AC_ENSURE_003, calls == [])

    for _ in KINDS:
        check()
