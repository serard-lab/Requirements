from typing import Protocol


class ITypedStore[T, TError: Exception](Protocol):
    def typed_key(self) -> tuple[str, int]: ...
