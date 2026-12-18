import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_006
from samples import expect_that
from targets_builder_g import PointBuilder


@pytest.mark.rac(AC_GEN_006.id)
def test_ac_gen_006() -> None:
    asyncio.run(_check())


async def _check() -> None:
    point = (
        (await PointBuilder().with_x(1).with_y(2).build_async())
        .value_or_throw()
        .resolved()
    )
    expect_that(AC_GEN_006, point.x == 1 and point.y == 2 and point.made_by_constructor)
