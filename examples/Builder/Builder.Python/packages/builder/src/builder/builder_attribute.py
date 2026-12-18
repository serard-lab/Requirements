class BuilderAttribute:
    """Marks a class whose builder builder-gen writes, as C#'s [Builder] attribute.

    It decorates the class:

        @BuilderAttribute(instantiation="factory:of", exception=InvalidOperation)
        class Money: ...

    builder-gen reads the decorator from the source, so its arguments are literals
    and names. instantiation is "init" by default: the class is made without
    arguments, then its fields are set. "ctor" passes the fields to the class in
    their order, "factory:<method>" passes them to a static method, and "custom"
    leaves create_instance to the builder's subclass. exception makes a typed
    builder, whose failures are that exception.
    """

    __slots__ = ("_exception", "_instantiation")

    def __init__(
        self, *, exception: type[object] | None = None, instantiation: str = "init"
    ) -> None:
        self._exception = exception
        self._instantiation = instantiation

    def __call__[T: type](self, cls: T) -> T:
        """Marks the class, and returns it unchanged."""
        return cls

    @property
    def exception(self) -> type[object] | None:
        return self._exception

    @exception.setter
    def exception(self, exception: type[object] | None) -> None:
        self._exception = exception

    @property
    def instantiation(self) -> str:
        return self._instantiation

    @instantiation.setter
    def instantiation(self, instantiation: str) -> None:
        self._instantiation = instantiation
