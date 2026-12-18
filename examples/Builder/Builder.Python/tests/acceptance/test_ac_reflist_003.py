import pytest
from builder import Reference, ReferenceList
from builder_requirements.ids_g import AC_REFLIST_003
from samples import Item, expect_that


@pytest.mark.rac(AC_REFLIST_003.id)
def test_ac_reflist_003() -> None:
    a, b, c, d = Item("a"), Item("b"), Item("c"), Item("d")
    items = ReferenceList[Item]()
    items.add_reference(Reference.resolved_to(a))
    items.add(b)
    items.insert(0, c)

    def sequence() -> list[Item]:
        return list(items.as_enumerable())

    expect_that(AC_REFLIST_003, sequence() == [c, a, b])
    items[1] = d
    expect_that(AC_REFLIST_003, sequence() == [c, d, b] and items.count == 3)
    items.remove_at(0)
    expect_that(
        AC_REFLIST_003,
        items.remove(b)
        and not items.remove(a)
        and items.count == 1
        and sequence() == [d],
    )
    items.clear()
    expect_that(AC_REFLIST_003, items.count == 0)
