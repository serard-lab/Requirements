import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_005
from samples import StrictProductBuilder, expect_that, members, messages, same
from targets_builder_g import ProductBuilder


@pytest.mark.rac(AC_GEN_005.id)
def test_ac_gen_005() -> None:
    asyncio.run(_check())


async def _check() -> None:
    built = (
        await StrictProductBuilder()
        .with_name("Pen")
        .with_tag("a")
        .with_tag("")
        .with_tag("b")
        .with_tag("")
        .build_async()
    )
    owner = ProductBuilder.__name__
    expect_that(
        AC_GEN_005,
        built.is_failure
        and same(
            members(built.validation_result), f"{owner}.tags[1]", f"{owner}.tags[3]"
        ),
    )
    expect_that(
        AC_GEN_005,
        same(messages(built.validation_result), "Tag 1 is empty.", "Tag 3 is empty."),
    )
