from collections.abc import Callable, Iterable, Iterator
from typing import Self

from .i_reference_list import IReferenceList
from .reference import Reference


class ReferenceList[TClass](IReferenceList[TClass]):
    """A list of references, which reads as the list of their objects.

    Iteration and queries skip the references that are not resolved yet, while
    indexes count every reference. Items compare with ==, as C# compares them with
    Equals.
    """

    __slots__ = ("_references",)

    def __init__(self) -> None:
        self._references: list[Reference[TClass]] = []

    @classmethod
    def with_references(cls, references: Iterable[Reference[TClass]]) -> Self:
        """A list that holds these references, as C#'s constructor with a list."""
        result = cls()
        for reference in references:
            result.add_reference(reference)
        return result

    @property
    def queryable(self) -> Iterable[TClass]:
        """The objects of the resolved references."""
        return self.as_enumerable()

    @property
    def count(self) -> int:
        """The number of references, resolved or not."""
        return len(self._references)

    def __len__(self) -> int:
        return self.count

    @property
    def is_read_only(self) -> bool:
        return False

    def __getitem__(self, key: int) -> TClass:
        """The object of the reference at an index, as C#'s indexer.

        Raises:
            IndexError: When no reference has the index.
            ReferenceNotResolvedException: When the reference is not resolved.
        """
        return self._at(key).resolved()

    def __setitem__(self, key: int, value: TClass) -> None:
        """Replaces the reference at an index with a reference to an object.

        Raises:
            IndexError: When no reference has the index.
        """
        self._at(key)
        self._references[key] = Reference.resolved_to(value)

    def as_enumerable(self) -> Iterable[TClass]:
        """BUILDER:OP-REFERENCE-LIST-AS-ENUMERABLE"""
        return self._resolved()

    def add_reference(self, reference: Reference[TClass]) -> None:
        """BUILDER:OP-REFERENCE-LIST-ADD-REFERENCE"""
        self._references.append(reference)

    def add(self, instance: TClass) -> None:
        """BUILDER:OP-REFERENCE-LIST-ADD"""
        self.add_reference(Reference.resolved_to(instance))

    def contains_reference(self, reference: Reference[TClass]) -> bool:
        """BUILDER:OP-REFERENCE-LIST-CONTAINS-REFERENCE"""
        return any(known is reference for known in self._references)

    def contains(self, instance: TClass) -> bool:
        """BUILDER:OP-REFERENCE-LIST-CONTAINS"""
        return instance in self._resolved()

    def element_at(self, index: int) -> TClass:
        """BUILDER:OP-REFERENCE-LIST-ELEMENT-AT"""
        return self[index]

    def any_matching(self, value: Callable[[TClass], bool]) -> bool:
        """BUILDER:OP-REFERENCE-LIST-ANY-MATCHING"""
        return any(value(item) for item in self._resolved())

    def any(self) -> bool:
        """BUILDER:OP-REFERENCE-LIST-ANY"""
        return len(self._resolved()) > 0

    def all(self, value: Callable[[TClass], bool]) -> bool:
        """BUILDER:OP-REFERENCE-LIST-ALL

        False as soon as a reference is not resolved, and True for an empty list.
        """
        return all(
            reference.is_resolved and value(reference.resolved())
            for reference in self._references
        )

    def where(self, predicate: Callable[[TClass], bool]) -> Iterable[TClass]:
        """BUILDER:OP-REFERENCE-LIST-WHERE"""
        return [item for item in self._resolved() if predicate(item)]

    def select[TOtherClass](
        self, mapper: Callable[[TClass], TOtherClass]
    ) -> Iterable[TOtherClass]:
        """BUILDER:OP-REFERENCE-LIST-SELECT"""
        return [mapper(item) for item in self._resolved()]

    def index_of(self, item: TClass) -> int:
        """BUILDER:OP-REFERENCE-LIST-INDEX-OF

        The index of the reference to an object, among every reference.

        Raises:
            ValueError: When no reference has the object.
        """
        index = self._find(item)
        if index < 0:
            raise ValueError("Item not found")
        return index

    def insert(self, index: int, item: TClass) -> None:
        """BUILDER:OP-REFERENCE-LIST-INSERT

        Raises:
            IndexError: When the index is not in the list, or just after it.
        """
        if not 0 <= index <= len(self._references):
            raise IndexError(f"No index {index}.")
        self._references.insert(index, Reference.resolved_to(item))

    def remove_at(self, index: int) -> None:
        """BUILDER:OP-REFERENCE-LIST-REMOVE-AT"""
        self._at(index)
        del self._references[index]

    def clear(self) -> None:
        """BUILDER:OP-REFERENCE-LIST-CLEAR"""
        self._references.clear()

    def copy_to(self, array: list[TClass], array_index: int) -> None:
        """BUILDER:OP-REFERENCE-LIST-COPY-TO"""
        for offset, item in enumerate(self._resolved()):
            array[array_index + offset] = item

    def remove(self, item: TClass) -> bool:
        """BUILDER:OP-REFERENCE-LIST-REMOVE"""
        index = self._find(item)
        if index < 0:
            return False
        del self._references[index]
        return True

    def get_enumerator(self) -> Iterator[TClass]:
        """BUILDER:OP-REFERENCE-LIST-GET-ENUMERATOR"""
        return iter(self)

    def __iter__(self) -> Iterator[TClass]:
        return iter(self._resolved())

    def _resolved(self) -> list[TClass]:
        return [
            reference.resolved()
            for reference in self._references
            if reference.is_resolved
        ]

    def _find(self, item: TClass) -> int:
        """The index of the first resolved reference to an object, or -1."""
        return next(
            (
                index
                for index, reference in enumerate(self._references)
                if reference.is_resolved and reference.resolved() == item
            ),
            -1,
        )

    def _at(self, index: int) -> Reference[TClass]:
        """The reference at an index. Negative indexes count from the end in Python,
        and not in C#, so they are refused."""
        if not 0 <= index < len(self._references):
            raise IndexError(f"No index {index}.")
        return self._references[index]
