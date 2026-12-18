import asyncio

import pytest
from builder import NestedDictionaryBuilder, VisitedObjects
from builder_requirements.ids_g import AC_DICT_004
from samples import Item, ItemBuilder, expect_that, rejected


@pytest.mark.rac(AC_DICT_004.id)
def test_ac_dict_004() -> None:
    asyncio.run(_check())


async def _check() -> None:
    # C#'s InvalidOperationException is the RuntimeError of value_or_throw on the failed build of the value.
    builder = NestedDictionaryBuilder[str, Item, ItemBuilder](ItemBuilder)
    builder.with_configured("a", lambda item: item.invalid())
    caught = await rejected(lambda: builder.build_async(VisitedObjects()))
    expect_that(
        AC_DICT_004,
        isinstance(caught, RuntimeError)
        and str(caught) == "Cannot get value from a failed result.",
    )
