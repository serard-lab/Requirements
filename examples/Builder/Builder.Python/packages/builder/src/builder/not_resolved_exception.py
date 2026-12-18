class NotResolvedException(Exception):
    """An object of a graph is not built yet."""

    def __init__(self, message: str) -> None:
        super().__init__(message)
