class ReferenceNotResolvedException(Exception):
    """A reference is read before a builder resolves it."""

    def __init__(self, message: str) -> None:
        super().__init__(message)
