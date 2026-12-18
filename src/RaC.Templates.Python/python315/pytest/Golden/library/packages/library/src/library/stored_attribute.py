class StoredAttribute:
    # The state goes here.

    @property
    def name(self) -> str | None:
        raise NotImplementedError

    @name.setter
    def name(self, name: str | None) -> None:
        raise NotImplementedError

    @property
    def kind(self) -> type[object] | None:
        raise NotImplementedError

    @kind.setter
    def kind(self, kind: type[object] | None) -> None:
        raise NotImplementedError
