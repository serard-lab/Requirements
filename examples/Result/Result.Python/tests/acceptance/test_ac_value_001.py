import pytest
from result import TypedResult
from result_requirements.ids_g import AC_VALUE_001
from samples import Kind, every_kind, expect_that, failed, ok, sample, thrown, typed_ok


@pytest.mark.rac(AC_VALUE_001.id)
def test_ac_value_001() -> None:
    def check(t: Kind) -> None:
        value = sample(t)
        expect_that(AC_VALUE_001, ok(value).value_or_throw() == value)
        expect_that(AC_VALUE_001, typed_ok(value).value_or_throw() == value)
        # C# throws an InvalidOperationException, which is a RuntimeError here.
        expect_that(
            AC_VALUE_001, isinstance(thrown(failed().value_or_throw), RuntimeError)
        )
        # The message of a typed failure names its error.
        cause = ValueError("boom")
        typed: TypedResult[object, ValueError] = TypedResult.failure(cause)
        caught = thrown(typed.value_or_throw)
        expect_that(
            AC_VALUE_001, isinstance(caught, RuntimeError) and str(cause) in str(caught)
        )

    for (t,) in every_kind(1):
        check(t)
