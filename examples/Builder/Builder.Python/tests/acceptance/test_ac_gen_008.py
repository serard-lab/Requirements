import asyncio

import pytest
from builder_requirements.ids_g import AC_GEN_008
from samples import UpperLabelBuilder, expect_that, thrown
from targets_builder_g import LabelBuilder


@pytest.mark.rac(AC_GEN_008.id)
def test_ac_gen_008() -> None:
    asyncio.run(_check())


async def _check() -> None:
    def make_label_builder() -> object:
        # mypy checks that LabelBuilder is abstract: --strict fails when this ignore is not needed.
        return LabelBuilder()  # type: ignore[abstract]

    # Python refuses it too: a subclass makes the label.
    expect_that(AC_GEN_008, isinstance(thrown(make_label_builder), TypeError))
    label = (
        (await UpperLabelBuilder().with_text("hello").build_async())
        .value_or_throw()
        .resolved()
    )
    expect_that(AC_GEN_008, label.text == "HELLO")
