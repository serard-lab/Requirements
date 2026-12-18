import asyncio

import pytest
from builder import (
    NestedDictionaryBuilder,
    ReferenceNotResolvedException,
    VisitedObjects,
)
from builder_requirements.ids_g import AC_DICT_003
from samples import Item, ItemBuilder, expect_that, rejected


@pytest.mark.rac(AC_DICT_003.id)
def test_ac_dict_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    def make() -> NestedDictionaryBuilder[str, Item, ItemBuilder]:
        return NestedDictionaryBuilder(ItemBuilder)

    shared = ItemBuilder().with_name("shared")
    built = (
        await make()
        .with_builder("a", shared)
        .with_builder("b", shared)
        .build_async(VisitedObjects())
    )
    expect_that(AC_DICT_003, built["a"] is built["b"] and shared.instantiations == 1)
    # The value builders see the visited objects of the parent: one that the parent visited is not built again.
    visited = VisitedObjects()
    pending = ItemBuilder()
    visited.is_visited(pending, pending)
    caught = await rejected(
        lambda: make().with_builder("a", pending).build_async(visited)
    )
    expect_that(AC_DICT_003, isinstance(caught, ReferenceNotResolvedException))
