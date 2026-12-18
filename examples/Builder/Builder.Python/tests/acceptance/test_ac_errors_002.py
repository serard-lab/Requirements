from typing import cast

import pytest
from builder import MemberName, ValidationResult
from builder_requirements.ids_g import AC_ERRORS_002
from samples import Item, expect_that, members, messages, same
from targets import InvalidOperation


@pytest.mark.rac(AC_ERRORS_002.id)
def test_ac_errors_002() -> None:
    name = MemberName("name", Item)
    size = MemberName("size", Item)
    validation = ValidationResult()
    validation.add_error(name, Exception("a"))
    # add_errors skips the None items of a list.
    validation.add_errors(
        name, [Exception("b"), cast(Exception, None), InvalidOperation("c")]
    )
    expect_that(AC_ERRORS_002, not validation.is_success)
    one = validation.to_validation_error()
    expect_that(
        AC_ERRORS_002,
        one.error_message == "a; b; c" and one.member_names == ("Item.name",),
    )

    validation.add_error_pairs([(size, Exception("d")), (name, Exception("e"))])
    both = validation.to_validation_error()
    expect_that(AC_ERRORS_002, same(messages(both), "a", "b", "c", "d", "e"))
    expect_that(AC_ERRORS_002, same(members(both), "Item.name", "Item.size"))
    # Each member keeps its messages in order.
    expect_that(AC_ERRORS_002, "a; b; c; e" in (both.error_message or ""))
