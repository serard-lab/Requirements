class Entries[T](list[T]):
    # The state goes here.

    def snapshot(self) -> list[T]:
        raise NotImplementedError

    def recent(self, count: int) -> list[T]:
        raise NotImplementedError
