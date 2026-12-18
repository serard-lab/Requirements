import pytest
from builder import MemberName, ValidationResult
from builder_requirements.ids_g import AC_ERRORS_004
from samples import Item, expect_that


@pytest.mark.rac(AC_ERRORS_004.id)
def test_ac_errors_004() -> None:
    validation = ValidationResult()
    validation.add_errors(MemberName("name", Item), [])
    expect_that(AC_ERRORS_004, not validation.is_success)
    error = validation.to_validation_error()
    expect_that(
        AC_ERRORS_004,
        error.error_message == "Validation failed."
        and error.member_names == ("Item.name",),
    )
