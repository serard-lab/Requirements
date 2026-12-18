"""Classes marked as builders, as Builder.Targets.cs declares them.

builder-gen writes a builder for each in targets_builder_g.py, named after it, such
as ProductBuilder. Their fields may be None, because a builder may leave any of
them unset.
"""

from builder import BuilderAttribute


class InvalidOperation(Exception):
    """C#'s InvalidOperationException, the error of the typed builders."""


@BuilderAttribute()
class Product:
    """Made without arguments, then given its fields: the default."""

    name: str | None = None
    price: float | None = None
    tags: list[str] | None = None
    scores: dict[str, int] | None = None


@BuilderAttribute()
class OrderLine:
    """An item of an order, which has a generated builder of its own."""

    sku: str | None = None
    quantity: int | None = None


@BuilderAttribute()
class Order:
    """Collections of a class marked as a builder: the generated builder builds
    their items."""

    lines: list[OrderLine] | None = None
    extras: dict[str, OrderLine] | None = None


@BuilderAttribute(instantiation="ctor")
class Point:
    """Made by its constructor, which takes the fields in their order."""

    x: int | None
    y: int | None

    def __init__(self, x: int | None, y: int | None) -> None:
        self.x = x
        self.y = y
        self.made_by_constructor = True


@BuilderAttribute(instantiation="factory:of")
class Money:
    """Made by its factory, which takes the fields in their order."""

    amount: int | None
    currency: str | None

    def __init__(
        self,
        amount: int | None = None,
        currency: str | None = None,
        *,
        made_by_factory: bool = False,
    ) -> None:
        self.amount = amount
        self.currency = currency
        self.made_by_factory = made_by_factory

    @staticmethod
    def of(amount: int | None, currency: str | None) -> Money:
        return Money(amount, currency, made_by_factory=True)


@BuilderAttribute(instantiation="custom")
class Label:
    """Made as the subclass of its builder says."""

    text: str | None = None


@BuilderAttribute(exception=InvalidOperation)
class Account:
    """Built in typed mode: its failures are an InvalidOperation."""

    owner: str | None = None
