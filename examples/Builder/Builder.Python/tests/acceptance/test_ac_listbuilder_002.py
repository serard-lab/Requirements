import asyncio

import pytest
from builder import ListBuilder, ReferenceNotResolvedException, VisitedObjects
from builder_requirements.ids_g import AC_LISTBUILDER_002
from samples import Item, ItemBuilder, expect_that, rejected


@pytest.mark.rac(AC_LISTBUILDER_002.id)
def test_ac_listbuilder_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    def make() -> ListBuilder[Item, ItemBuilder]:
        return ListBuilder(ItemBuilder)

    shared = ItemBuilder().with_name("shared")
    built = (
        await make()
        .add_builder(shared)
        .add_builder(shared)
        .build_async(VisitedObjects())
    )
    expect_that(
        AC_LISTBUILDER_002,
        len(built) == 2 and built[0] is built[1] and shared.instantiations == 1,
    )
    visited = VisitedObjects()
    pending = ItemBuilder()
    visited.is_visited(pending, pending)
    caught = await rejected(lambda: make().add_builder(pending).build_async(visited))
    expect_that(AC_LISTBUILDER_002, isinstance(caught, ReferenceNotResolvedException))
