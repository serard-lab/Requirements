import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_002
from samples import expect_that
from targets_builder_g import ProductBuilder


@pytest.mark.rac(AC_GEN_002.id)
def test_ac_gen_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    built = await (
        ProductBuilder()
        .with_tag("new")
        .with_tag("sale")
        .with_score("math", 1)
        .with_score("art", 2)
        .with_score("math", 3)
        .build_async()
    )
    product = built.value_or_throw().resolved()
    expect_that(AC_GEN_002, product.tags == ["new", "sale"])
    expect_that(AC_GEN_002, product.scores == {"math": 3, "art": 2})

    tags = ["kept"]
    scores = {"kept": 1}
    given = (
        (await ProductBuilder().with_tags(tags).with_scores(scores).build_async())
        .value_or_throw()
        .resolved()
    )
    expect_that(AC_GEN_002, given.tags is tags and given.scores is scores)
    configured = (
        await ProductBuilder()
        .with_scores(lambda entries: entries.with_("x", 9))
        .build_async()
    )
    expect_that(AC_GEN_002, configured.value_or_throw().resolved().scores == {"x": 9})
