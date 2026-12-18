from typing import cast

import pytest
from builder import MemberName, ValidationResult
from builder_requirements.ids_g import AC_ERRORS_003
from samples import Item, expect_that, thrown


@pytest.mark.rac(AC_ERRORS_003.id)
def test_ac_errors_003() -> None:
    # C#'s ArgumentNullException is a TypeError.
    validation = ValidationResult()
    name = MemberName("name", Item)
    expect_that(
        AC_ERRORS_003,
        isinstance(
            thrown(validation.add_error, name, cast(Exception, None)), TypeError
        ),
    )
    expect_that(
        AC_ERRORS_003,
        isinstance(
            thrown(validation.add_errors, name, cast(list[Exception], None)), TypeError
        ),
    )
    pairs = cast(list[tuple[MemberName, Exception]], None)
    expect_that(
        AC_ERRORS_003, isinstance(thrown(validation.add_error_pairs, pairs), TypeError)
    )
    expect_that(AC_ERRORS_003, validation.is_success)
