import pytest
from builder import MemberName, VisitedObjects
from builder_requirements.ids_g import AC_GRAPH_003
from samples import Item, ProbeBuilder, expect_that


@pytest.mark.rac(AC_GRAPH_003.id)
def test_ac_graph_003() -> None:
    visited = VisitedObjects()
    builder = ProbeBuilder()
    expect_that(AC_GRAPH_003, not visited.is_visited(None, builder))
    first = MemberName("name", Item)
    equal = MemberName("name", Item)
    expect_that(AC_GRAPH_003, first == equal and first is not equal)
    expect_that(
        AC_GRAPH_003,
        not visited.is_visited(first, builder) and visited.is_visited(first, builder),
    )
    expect_that(
        AC_GRAPH_003,
        not visited.is_visited(equal, builder) and visited.is_visited(equal, builder),
    )
