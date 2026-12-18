from collections.abc import Callable

import pytest


@pytest.fixture(autouse=True)
def _rac_id(
    request: pytest.FixtureRequest, record_property: Callable[[str, object], None]
) -> None:
    """Writes the ID of the test's rac marker in its JUnit report, where rac test reads it."""
    marker = request.node.get_closest_marker("rac")
    if marker is not None:
        record_property("rac_id", marker.args[0])
