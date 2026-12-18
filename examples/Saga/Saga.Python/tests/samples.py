"""What the tests of the criteria share, as the specification's OrderFixture."""

from saga import OrderContext, OrderPlaced, OrderSaga, StockReserved
from saga_requirements.ids_g import Criterion

ORDER = "O42"
"""The order of every check."""

SCOPES: tuple[bool, ...] = (False, True)
"""The scopes of the specification: the retry switch off, "direct", and on, "retry". A check of a feature that the
switch controls, or that requires one of its states, runs in the scopes where it applies."""


def create(retry: bool) -> OrderSaga:
    """A new saga for the order, with the retry switch of the scope."""
    return OrderSaga(OrderContext(ORDER, retry))


def awaiting_payment(retry: bool) -> OrderSaga:
    """A saga whose stock is reserved, and which waits for its first payment."""
    saga = create(retry)
    saga.handle(OrderPlaced(ORDER, "E1"))
    saga.handle(StockReserved(ORDER, "E2"))
    return saga


def expect_that(criterion: Criterion, condition: bool) -> None:
    """Fails the criterion's test, with its message, when a condition is false."""
    assert condition, criterion.failure
