from collections.abc import Iterable

import pytest
from builder import Reference, ReferenceList, ReferenceNotResolvedException
from builder_requirements.ids_g import AC_REFLIST_001
from samples import Item, expect_that, thrown


@pytest.mark.rac(AC_REFLIST_001.id)
def test_ac_reflist_001() -> None:
    # A reference list holds objects, as C#'s class constraint says: items stand for the specification's strings.
    a, b = Item("a"), Item("b")
    items = ReferenceList.with_references(
        [
            Reference.resolved_to(a),
            Reference[Item].unresolved(),
            Reference.resolved_to(b),
        ]
    )
    expect_that(
        AC_REFLIST_001, items.count == 3 and len(items) == 3 and not items.is_read_only
    )

    def names(values: Iterable[Item]) -> list[str]:
        return [item.name for item in values]

    expect_that(
        AC_REFLIST_001,
        names(items.as_enumerable()) == ["a", "b"]
        and names(items.queryable) == ["a", "b"],
    )
    expect_that(
        AC_REFLIST_001,
        names(items) == ["a", "b"] and names(items.get_enumerator()) == ["a", "b"],
    )
    blank = Item("-")
    copy = [blank] * 4
    items.copy_to(copy, 1)
    expect_that(
        AC_REFLIST_001,
        copy[0] is blank and copy[1] is a and copy[2] is b and copy[3] is blank,
    )
    expect_that(AC_REFLIST_001, items.element_at(0) is a and items[2] is b)
    expect_that(
        AC_REFLIST_001,
        isinstance(thrown(items.element_at, 1), ReferenceNotResolvedException),
    )
    expect_that(
        AC_REFLIST_001,
        isinstance(thrown(items.__getitem__, 1), ReferenceNotResolvedException),
    )
    # Negative indexes count from the end in Python, and not in C#: the list refuses them.
    expect_that(AC_REFLIST_001, isinstance(thrown(items.__getitem__, -1), IndexError))
    expect_that(AC_REFLIST_001, list(ReferenceList[Item]().as_enumerable()) == [])
