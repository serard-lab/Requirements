import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_003
from samples import expect_that
from targets import OrderLine
from targets_builder_g import OrderBuilder


@pytest.mark.rac(AC_GEN_003.id)
def test_ac_gen_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    def line(sku: str, quantity: int | None = None) -> OrderLine:
        made = OrderLine()
        made.sku = sku
        made.quantity = quantity
        return made

    def skus(lines: list[OrderLine] | None) -> list[str | None]:
        return [item.sku for item in lines or []]

    given = line("GIVEN", 5)
    built = await (
        OrderBuilder()
        .with_line(lambda item: item.with_sku("A").with_quantity(1))
        .with_line(given)
        .with_extra("gift", lambda item: item.with_sku("G"))
        .build_async()
    )
    order = built.value_or_throw().resolved()
    # The given lines come before the built ones.
    expect_that(
        AC_GEN_003,
        skus(order.lines) == ["GIVEN", "A"]
        and order.lines is not None
        and order.lines[0] is given,
    )
    expect_that(
        AC_GEN_003,
        order.extras is not None
        and len(order.extras) == 1
        and order.extras["gift"].sku == "G",
    )

    # A bulk configuration replaces the lines added before it.
    rebuilt = await (
        OrderBuilder()
        .with_line(lambda item: item.with_sku("dropped"))
        .with_lines(
            lambda lines: lines.add_configured(lambda item: item.with_sku("X")).add(
                line("Y")
            )
        )
        .with_extras(lambda extras: extras.with_("k", line("K")))
        .build_async()
    )
    replaced = rebuilt.value_or_throw().resolved()
    expect_that(
        AC_GEN_003,
        skus(replaced.lines) == ["Y", "X"]
        and replaced.extras is not None
        and replaced.extras["k"].sku == "K",
    )

    lines = [given]
    kept = (
        (await OrderBuilder().with_lines(lines).build_async())
        .value_or_throw()
        .resolved()
    )
    expect_that(AC_GEN_003, kept.lines is lines)
