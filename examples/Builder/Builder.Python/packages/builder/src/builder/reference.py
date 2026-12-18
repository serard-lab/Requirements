from threading import Lock
from typing import Self, cast

from .reference_not_resolved_exception import ReferenceNotResolvedException


class Reference[TClass]:
    """A handle on an object that may not exist yet.

    A builder hands it out before it builds, and resolves it once, with the object
    that it built. Other objects of a graph keep the handle and read the object
    later. Two references are equal when they are the same handle, as C#'s classes
    compare.
    """

    __slots__ = ("_is_resolved", "_lock", "_referenced")

    def __init__(self) -> None:
        self._is_resolved = False
        self._referenced: TClass | None = None
        # Threads that resolve at once: one wins, the others raise.
        self._lock = Lock()

    @classmethod
    def with_reference(cls, reference: TClass) -> Self:
        """A resolved reference, as C#'s constructor with an object."""
        return cls().resolve(reference)

    @property
    def is_resolved(self) -> bool:
        return self._is_resolved

    @staticmethod
    def unresolved() -> Reference[TClass]:
        """BUILDER:OP-REFERENCE-UNRESOLVED"""
        return Reference()

    @staticmethod
    def resolved_to(reference: TClass) -> Reference[TClass]:
        """BUILDER:OP-REFERENCE-RESOLVED-TO"""
        return Reference.with_reference(reference)

    def resolve(self, referenced: TClass) -> Self:
        """BUILDER:OP-RESOLVE

        Raises:
            TypeError: When the object is None.
            RuntimeError: When the reference is already resolved. C# throws an
                InvalidOperationException.
        """
        if referenced is None:
            raise TypeError("referenced must not be None.")
        with self._lock:
            if self._is_resolved:
                raise RuntimeError("Reference already resolved.")
            self._referenced = referenced
            self._is_resolved = True
        return self

    def try_resolved(self) -> TClass | None:
        """The object, or None when the reference is not resolved. C#'s TryResolved
        returns it through an out parameter."""
        return self._referenced if self._is_resolved else None

    def resolved(self) -> TClass:
        """BUILDER:OP-RESOLVED

        Raises:
            ReferenceNotResolvedException: When the reference is not resolved.
        """
        if not self._is_resolved:
            raise ReferenceNotResolvedException("Reference not resolved.")
        return cast(TClass, self._referenced)
