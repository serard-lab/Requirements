import asyncio

import pytest
from builder_requirements.ids_g import AC_GRAPH_002
from samples import TeamBuilder, expect_that


@pytest.mark.rac(AC_GRAPH_002.id)
def test_ac_graph_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    built = await TeamBuilder("Core", "Ada", "Grace").build_async()
    team = built.value_or_throw().resolved()
    expect_that(
        AC_GRAPH_002,
        team.name == "Core"
        and [member.name for member in team.members] == ["Ada", "Grace"],
    )
    expect_that(AC_GRAPH_002, all(member.team is team for member in team.members))
