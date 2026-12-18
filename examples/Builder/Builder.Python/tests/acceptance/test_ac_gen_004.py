import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_004
from samples import StrictProductBuilder, expect_that, members, messages, same
from targets_builder_g import ProductBuilder


@pytest.mark.rac(AC_GEN_004.id)
def test_ac_gen_004() -> None:
    asyncio.run(_check())


async def _check() -> None:
    built = await StrictProductBuilder().with_price(-1).build_async()
    expect_that(AC_GEN_004, built.is_failure)
    expect_that(
        AC_GEN_004,
        same(
            messages(built.validation_result),
            "Name is required.",
            "Price is negative.",
            "Prices start at 0.",
        ),
    )
    # A member is named by the generated builder, whatever subclass validates it.
    owner = ProductBuilder.__name__
    expect_that(
        AC_GEN_004,
        same(members(built.validation_result), f"{owner}.name", f"{owner}.price"),
    )
    expect_that(
        AC_GEN_004,
        (
            await StrictProductBuilder().with_name("Pen").with_price(0).build_async()
        ).is_success,
    )
