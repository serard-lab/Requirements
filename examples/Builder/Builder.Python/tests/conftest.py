from collections.abc import Callable
from pathlib import Path

import pytest
from builder_gen import generate

# The builders of the targets, which the tests import. The sources are read-only in
# rac's containers, so the generated module is committed: builder-gen writes it only
# when it changed, and says how to write it when it cannot.
generate([Path(__file__).parent / "targets.py"])


@pytest.fixture(autouse=True)
def _rac_id(
    request: pytest.FixtureRequest, record_property: Callable[[str, object], None]
) -> None:
    """Writes the ID of the test's rac marker in its JUnit report, where rac test reads it."""
    marker = request.node.get_closest_marker("rac")
    if marker is not None:
        record_property("rac_id", marker.args[0])
