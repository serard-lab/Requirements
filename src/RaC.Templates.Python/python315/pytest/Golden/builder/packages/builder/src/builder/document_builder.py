from collections.abc import Sequence
from typing import Self

from result import Result

from .build_error import BuildError
from .document import Document


class DocumentBuilder:
    # The state goes here.

    @property
    def title(self) -> str | None:
        raise NotImplementedError

    @property
    def sections(self) -> Sequence[str]:
        raise NotImplementedError

    def set_title(self, title: str) -> Self:
        """BUILDER:OP-SET-TITLE"""
        raise NotImplementedError("BUILDER:OP-SET-TITLE")

    def add_section(self, section: str) -> Self:
        """BUILDER:OP-ADD-SECTION"""
        raise NotImplementedError("BUILDER:OP-ADD-SECTION")

    def build(self) -> Result[Document, BuildError]:
        """BUILDER:OP-BUILD"""
        raise NotImplementedError("BUILDER:OP-BUILD")
