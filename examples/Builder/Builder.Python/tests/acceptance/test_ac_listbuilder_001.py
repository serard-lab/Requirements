import asyncio

import pytest
from builder import ListBuilder, VisitedObjects
from builder_requirements.ids_g import AC_LISTBUILDER_001
from samples import Item, ItemBuilder, expect_that


@pytest.mark.rac(AC_LISTBUILDER_001.id)
def test_ac_listbuilder_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    a, b = Item("a"), Item("b")
    builder = ListBuilder[Item, ItemBuilder](ItemBuilder)
    expect_that(
        AC_LISTBUILDER_001,
        builder.add_configured(lambda item: item.with_name("c")) is builder,
    )
    expect_that(AC_LISTBUILDER_001, builder.add(a) is builder)
    expect_that(
        AC_LISTBUILDER_001, builder.add_builder(ItemBuilder().with_name("d")) is builder
    )
    builder.add(b)
    built = await builder.build_async(VisitedObjects())
    expect_that(
        AC_LISTBUILDER_001, [item.name for item in built] == ["a", "b", "c", "d"]
    )
    expect_that(AC_LISTBUILDER_001, built[0] is a and built[1] is b)
    expect_that(
        AC_LISTBUILDER_001,
        await ListBuilder[Item, ItemBuilder](ItemBuilder).build_async(VisitedObjects())
        == [],
    )
