import pytest
from builder import MemberName, ValidationResult
from builder_requirements.ids_g import AC_TYPED_003
from result import ValidatedResult
from samples import Item, TypedProbeBuilder, expect_that
from targets import InvalidOperation


@pytest.mark.rac(AC_TYPED_003.id)
def test_ac_typed_003() -> None:
    validation = ValidationResult()
    validation.add_error(MemberName("name", Item), Exception("invalid"))
    exception = TypedProbeBuilder().untyped_exception(
        ValidatedResult.success(validation)
    )
    expect_that(
        AC_TYPED_003,
        isinstance(exception, InvalidOperation) and str(exception) == "invalid",
    )
