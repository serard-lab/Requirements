import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_001
from samples import expect_that
from targets_builder_g import ProductBuilder


@pytest.mark.rac(AC_GEN_001.id)
def test_ac_gen_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    builder = ProductBuilder()
    expect_that(AC_GEN_001, builder.with_name("Pen").with_price(3) is builder)
    product = (await builder.build_async()).value_or_throw().resolved()
    expect_that(
        AC_GEN_001,
        product.name == "Pen"
        and product.price == 3
        and product.tags is None
        and product.scores is None,
    )
    empty = (await ProductBuilder().build_async()).value_or_throw().resolved()
    expect_that(AC_GEN_001, empty.name is None and empty.price is None)
