import asyncio

import pytest
from builder import NestedDictionaryBuilder, VisitedObjects
from builder_requirements.ids_g import AC_DICT_002
from samples import Item, ItemBuilder, expect_that


@pytest.mark.rac(AC_DICT_002.id)
def test_ac_dict_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    direct = Item("direct")

    def make() -> NestedDictionaryBuilder[str, Item, ItemBuilder]:
        return NestedDictionaryBuilder(ItemBuilder)

    builder = make()
    expect_that(AC_DICT_002, builder.with_("value", direct) is builder)
    expect_that(
        AC_DICT_002,
        builder.with_configured("configured", lambda item: item.with_name("configured"))
        is builder,
    )
    expect_that(
        AC_DICT_002,
        builder.with_builder("builder", ItemBuilder().with_name("builder")) is builder,
    )
    built = await builder.build_async(VisitedObjects())
    expect_that(AC_DICT_002, len(built) == 3 and built["value"] is direct)
    expect_that(
        AC_DICT_002,
        built["configured"].name == "configured" and built["builder"].name == "builder",
    )
    expect_that(AC_DICT_002, await make().build_async(VisitedObjects()) == {})

    # The last entry of a key wins, whatever its kind.
    overridden = await (
        make()
        .with_configured("a", lambda item: item.with_name("built"))
        .with_("a", direct)
        .with_("b", direct)
        .with_configured("b", lambda item: item.with_name("built"))
        .with_("c", direct)
        .with_builder("c", ItemBuilder().with_name("builder"))
        .build_async(VisitedObjects())
    )
    expect_that(
        AC_DICT_002,
        overridden["a"] is direct
        and overridden["b"].name == "built"
        and overridden["c"].name == "builder",
    )
