import pytest
from builder import Reference, ReferenceList
from builder_requirements.ids_g import AC_REFLIST_002
from samples import Item, expect_that, thrown


@pytest.mark.rac(AC_REFLIST_002.id)
def test_ac_reflist_002() -> None:
    ab, equal_to_ab, abc = Item("ab"), Item("ab"), Item("abc")
    unresolved = Reference[Item].unresolved()
    first = Reference.resolved_to(ab)
    items = ReferenceList.with_references(
        [first, unresolved, Reference.resolved_to(abc)]
    )
    expect_that(
        AC_REFLIST_002,
        items.any()
        and items.any_matching(lambda item: item.name == "abc")
        and not items.any_matching(lambda item: item.name == "x"),
    )
    expect_that(
        AC_REFLIST_002,
        not ReferenceList[Item]().any()
        and not ReferenceList.with_references([unresolved]).any(),
    )
    # all is False as soon as one reference is unresolved, and True for an empty list.
    expect_that(
        AC_REFLIST_002,
        not items.all(lambda item: len(item.name) >= 2)
        and ReferenceList[Item]().all(lambda _: False),
    )
    resolved = ReferenceList.with_references([first, Reference.resolved_to(abc)])
    expect_that(AC_REFLIST_002, resolved.all(lambda item: len(item.name) >= 2))
    where = list(items.where(lambda item: len(item.name) > 2))
    expect_that(
        AC_REFLIST_002,
        where == [abc] and list(items.select(lambda item: len(item.name))) == [2, 3],
    )
    # Items compare with ==, which Item leaves to identity: an equal item is another item.
    expect_that(AC_REFLIST_002, items.contains(ab) and not items.contains(equal_to_ab))
    expect_that(
        AC_REFLIST_002,
        items.contains_reference(first)
        and not items.contains_reference(Reference.resolved_to(ab)),
    )
    # An index counts the unresolved references too.
    expect_that(AC_REFLIST_002, items.index_of(abc) == 2)
    missing = thrown(items.index_of, equal_to_ab)
    expect_that(
        AC_REFLIST_002,
        isinstance(missing, ValueError) and str(missing) == "Item not found",
    )
