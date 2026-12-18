import asyncio

import pytest
from builder import Reference, VisitedObjects
from builder_requirements.ids_g import AC_GRAPH_001
from result import ValidatedResult
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_GRAPH_001.id)
def test_ac_graph_001() -> None:
    asyncio.run(_check())


async def _check() -> None:
    nested: list[ValidatedResult[Reference[str]]] = []
    builder = ProbeBuilder()

    async def instantiate(
        reference: Reference[str], visited: VisitedObjects, token: asyncio.Event | None
    ) -> ValidatedResult[Reference[str]]:
        nested.append(await builder.build_async(visited, token))
        return ValidatedResult.success(reference.resolve("recursive"))

    builder.on_instantiate = instantiate
    # A build that waited for itself would never end: the check gives it 5 seconds.
    built = await asyncio.wait_for(builder.build_async(), 5)
    # The nested build met the builder in the visited objects: it returned the reference before its resolution.
    expect_that(
        AC_GRAPH_001,
        len(nested) == 1
        and nested[0].is_success
        and nested[0].value_or_throw() is builder.reference(),
    )
    expect_that(
        AC_GRAPH_001,
        built.value_or_throw().resolved() == "recursive"
        and builder.instantiations == 1,
    )
