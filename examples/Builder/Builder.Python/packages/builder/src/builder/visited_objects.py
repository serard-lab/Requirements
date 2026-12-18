from .i_builder import IBuilder


class VisitedObjects:
    """The objects that a build of a graph has met, by identity: a builder that
    meets itself again returns its reference instead of building twice."""

    __slots__ = ("_visited",)

    def __init__(self) -> None:
        # By id, with the object itself, which stays alive so that its id is not reused.
        self._visited: dict[int, tuple[object, IBuilder]] = {}

    def is_visited(self, obj: object | None, builder: IBuilder) -> bool:
        """BUILDER:OP-IS-VISITED

        Whether the object was met before. The first call with an object records it,
        with the builder that met it, and returns False. None is never visited.
        """
        if obj is None:
            return False
        if id(obj) in self._visited:
            return True
        self._visited[id(obj)] = (obj, builder)
        return False
