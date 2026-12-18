"""Writes the builders of the classes that BuilderAttribute marks, for builder.

For each source, such as targets.py, it writes targets_builder_g.py next to it,
formatted by Ruff. It writes a file only when its text changes, so that a
committed builder can be checked where the sources are read-only.
"""

import os
import subprocess
import sys
from collections.abc import Iterable
from pathlib import Path

from .read import read
from .write import write

__all__ = ["generate", "output_of"]


def output_of(source: Path) -> Path:
    """The module that holds the builders of a source: targets.py gives
    targets_builder_g.py."""
    return source.with_name(f"{source.stem}_builder_g.py")


def generate(sources: Iterable[Path]) -> list[Path]:
    """Writes the builders of every source, and returns the files that changed.

    The builders of one source may build the targets of another, so every source
    is read first.

    Raises:
        ValueError: When a target cannot have a builder, with the reason.
        RuntimeError: When a builder is out of date and cannot be written, with the
            command that writes it.
    """
    read_sources = [
        (path, read(str(path), path.read_text(encoding="utf-8"))) for path in sources
    ]
    known = {
        target.name: target for _, source in read_sources for target in source.targets
    }
    written: list[Path] = []
    for path, source in read_sources:
        output = output_of(path)
        text = _formatted(write(source, _module(path), known), output)
        if output.exists() and output.read_text(encoding="utf-8") == text:
            continue
        try:
            output.write_text(text, encoding="utf-8", newline="\n")
        except OSError as error:
            folder = os.path.relpath(output.parent)
            raise RuntimeError(
                f"{output} is out of date and cannot be written here ({error}). Run"
                " builder-gen where it can write, such as with rac run --write"
                f" {folder} -- uv run builder-gen {os.path.relpath(path)}."
            ) from error
        written.append(output)
    return written


def _module(source: Path) -> str:
    """How the generated module imports its source: relatively in a package, or by
    its name from a folder on the path, such as the tests."""
    package = (source.parent / "__init__.py").exists()
    return f".{source.stem}" if package else source.stem


def _formatted(text: str, path: Path) -> str:
    """The text as Ruff sorts its imports and formats it, with the settings of the
    project that holds the path."""
    name = ["--stdin-filename", str(path), "-"]
    sorted_text = _ruff(["check", "--select", "I", "--fix", "--exit-zero", *name], text)
    return _ruff(["format", *name], sorted_text)


def _ruff(arguments: list[str], text: str) -> str:
    done = subprocess.run(
        [sys.executable, "-m", "ruff", "--quiet", *arguments],
        input=text,
        capture_output=True,
        text=True,
        check=False,
    )
    if done.returncode != 0:
        raise RuntimeError(f"ruff {arguments[0]} failed: {done.stderr.strip()}")
    return done.stdout
