import asyncio

import pytest
from builder import BuilderList
from builder_requirements.ids_g import AC_BUILDERLIST_002
from samples import Item, ItemBuilder, expect_that


@pytest.mark.rac(AC_BUILDERLIST_002.id)
def test_ac_builderlist_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builders = (
        BuilderList[Item, ItemBuilder](ItemBuilder)
        .new(lambda builder: builder.with_name("a"))
        .new(lambda builder: builder.with_name("b"))
    )
    references = builders.as_reference_list()
    expect_that(AC_BUILDERLIST_002, references.count == 2 and not references.any())
    expect_that(
        AC_BUILDERLIST_002,
        all(references.contains_reference(builder.reference()) for builder in builders),
    )
    for builder in builders:
        await builder.build_async()
    expect_that(
        AC_BUILDERLIST_002,
        list(references.select(lambda item: item.name)) == ["a", "b"],
    )
