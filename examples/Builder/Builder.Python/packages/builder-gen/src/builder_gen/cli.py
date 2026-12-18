"""The builder-gen command: builder-gen <source.py>..."""

import sys
from collections.abc import Sequence
from pathlib import Path

from . import generate


def main(argv: Sequence[str] | None = None) -> int:
    """Writes the builders of the sources that the arguments name, and returns the
    exit code: 0, 1 when a builder cannot be written, 2 without a source."""
    arguments = list(sys.argv[1:] if argv is None else argv)
    if not arguments:
        sys.stderr.write("usage: builder-gen <source.py>...\n")
        return 2
    try:
        written = generate(Path(argument) for argument in arguments)
    except (OSError, RuntimeError, SyntaxError, ValueError) as error:
        sys.stderr.write(f"builder-gen: {error}\n")
        return 1
    for path in written:
        sys.stdout.write(f"builder-gen wrote {path}\n")
    return 0
