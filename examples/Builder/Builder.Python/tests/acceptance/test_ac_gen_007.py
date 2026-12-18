import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_007
from samples import expect_that
from targets_builder_g import MoneyBuilder


@pytest.mark.rac(AC_GEN_007.id)
def test_ac_gen_007() -> None:
    asyncio.run(_check())


async def _check() -> None:
    money = (
        (await MoneyBuilder().with_amount(9).with_currency("EUR").build_async())
        .value_or_throw()
        .resolved()
    )
    expect_that(
        AC_GEN_007,
        money.amount == 9 and money.currency == "EUR" and money.made_by_factory,
    )
