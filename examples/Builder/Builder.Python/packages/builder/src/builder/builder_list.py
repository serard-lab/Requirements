from collections.abc import Callable
from typing import Any, Self, cast

from .i_reference_builder import IReferenceBuilder
from .reference_list import ReferenceList


class BuilderList[TClass, TBuilder: IReferenceBuilder[Any]](list[TBuilder]):
    """A list of builders, which makes them and hands out their references.

    Python checks no type argument, so the list takes the class of its builders,
    which new makes.
    """

    def __init__(self, builder_class: type[TBuilder]) -> None:
        super().__init__()
        self._builder_class = builder_class

    def as_reference_list(self) -> ReferenceList[TClass]:
        """BUILDER:OP-BUILDER-LIST-AS-REFERENCE-LIST"""
        return ReferenceList.with_references(
            cast(IReferenceBuilder[TClass], builder).reference() for builder in self
        )

    def new(self, body: Callable[[TBuilder], object]) -> Self:
        """BUILDER:OP-BUILDER-LIST-NEW"""
        builder = self._builder_class()
        body(builder)
        self.append(builder)
        return self
