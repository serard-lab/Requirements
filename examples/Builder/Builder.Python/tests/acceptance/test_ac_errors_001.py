import pytest
from builder import ValidationResult
from builder_requirements.ids_g import AC_ERRORS_001
from samples import expect_that


@pytest.mark.rac(AC_ERRORS_001.id)
def test_ac_errors_001() -> None:
    validation = ValidationResult()
    expect_that(AC_ERRORS_001, validation.is_success)
    error = validation.to_validation_error()
    expect_that(
        AC_ERRORS_001,
        error.error_message == "Validation failed." and error.member_names == (),
    )
