import asyncio

import pytest
from builder import BuilderList
from builder_requirements.ids_g import AC_BUILDERLIST_001
from samples import Item, ItemBuilder, expect_that


@pytest.mark.rac(AC_BUILDERLIST_001.id)
def test_ac_builderlist_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builders = BuilderList[Item, ItemBuilder](ItemBuilder)
    expect_that(
        AC_BUILDERLIST_001,
        builders.new(lambda builder: builder.with_name("first")).new(
            lambda builder: builder.with_name("second")
        )
        is builders,
    )
    expect_that(AC_BUILDERLIST_001, len(builders) == 2)
    built = [
        (await builder.build_async()).value_or_throw().resolved().name
        for builder in builders
    ]
    expect_that(AC_BUILDERLIST_001, built == ["first", "second"])
