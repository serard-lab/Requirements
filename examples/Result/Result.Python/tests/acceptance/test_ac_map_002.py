import pytest
from result_requirements.ids_g import AC_MAP_002
from samples import (
    Kind,
    Sample,
    error,
    every_kind,
    expect_that,
    failed,
    sample,
    typed_failed,
)


@pytest.mark.rac(AC_MAP_002.id)
def test_ac_map_002() -> None:
    def check(u: Kind, e: Kind) -> None:
        calls: list[Sample] = []

        def mapper(value: Sample) -> Sample:
            calls.append(value)
            return sample(u)

        validated = failed().map(mapper)
        expect_that(
            AC_MAP_002,
            validated.is_failure and validated.validation_results == (error(),),
        )
        typed_error = sample(e)
        expect_that(
            AC_MAP_002,
            typed_failed(typed_error).map(mapper) == typed_failed(typed_error),
        )
        expect_that(AC_MAP_002, calls == [])

    for u, e in every_kind(2):
        check(u, e)
