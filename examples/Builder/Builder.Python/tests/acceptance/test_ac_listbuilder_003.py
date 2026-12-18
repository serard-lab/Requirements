import asyncio

import pytest
from builder import ListBuilder, VisitedObjects
from builder_requirements.ids_g import AC_LISTBUILDER_003
from samples import Item, ItemBuilder, expect_that, rejected


@pytest.mark.rac(AC_LISTBUILDER_003.id)
def test_ac_listbuilder_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    # C#'s InvalidOperationException is the RuntimeError of value_or_throw on the failed build of the item.
    builder = ListBuilder[Item, ItemBuilder](ItemBuilder).add_configured(
        lambda item: item.invalid()
    )
    caught = await rejected(lambda: builder.build_async(VisitedObjects()))
    expect_that(
        AC_LISTBUILDER_003,
        isinstance(caught, RuntimeError)
        and str(caught) == "Cannot get value from a failed result.",
    )
