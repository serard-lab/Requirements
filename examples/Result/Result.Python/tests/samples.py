"""What the tests of the criteria share: samples, errors and the check itself."""

from collections.abc import Awaitable, Callable, Iterator, Sized
from itertools import product
from typing import Literal

from result import (
    PendingTypedResult,
    PendingValidatedResult,
    TypedResult,
    ValidatedResult,
    ValidationError,
)
from result_requirements.ids_g import Criterion

type Kind = Literal["int", "str"]
type Sample = int | str

KINDS: tuple[Kind, ...] = ("int", "str")
"""The types that the generic checks run with. The specification names two:
integers and text."""


def sample(kind: Kind, number: int = 42) -> Sample:
    """A value of a kind, as Samples.Of in the specification: 42, or "value-42"."""
    return number if kind == "int" else f"value-{number}"


def every_kind(count: int) -> Iterator[tuple[Kind, ...]]:
    """Every combination of kinds, one per type parameter, as the specification's
    [Domain] gives them. Python checks no type argument, so a check counts only the
    type parameters whose values it makes."""
    return product(KINDS, repeat=count)


def expect_that(criterion: Criterion, condition: bool) -> None:
    """Fails the criterion's test, with its message, when a condition is false."""
    assert condition, criterion.failure


def error(number: int = 1) -> ValidationError:
    """A validation error: "error-1" about Member1."""
    return ValidationError(f"error-{number}", [f"Member{number}"])


def length(value: object) -> int:
    """The length of a value's text, which the specification's mappers use:
    x.ToString().Length."""
    return len(str(value))


def thrown(action: Callable[[], object]) -> Exception | None:
    """What an action raises, or None when it returns."""
    try:
        action()
    except Exception as caught:  # noqa: BLE001 - the checks read whatever is raised.
        return caught
    return None


async def rejected(action: Callable[[], Awaitable[object]]) -> Exception | None:
    """What an awaited action raises, or None when it returns."""
    try:
        await action()
    except Exception as caught:  # noqa: BLE001 - the checks read whatever is raised.
        return caught
    return None


class InvalidOperationError(Exception):
    """C#'s InvalidOperationException, the error that the from_try checks expect."""


class ObjectDisposedError(InvalidOperationError):
    """C#'s ObjectDisposedException, a subclass of the expected error."""


class ArgumentError(Exception):
    """C#'s ArgumentException, an error that the from_try checks do not expect."""


def ok(value: Sample) -> ValidatedResult[Sample]:
    """A validated success."""
    return ValidatedResult.success(value)


def failed(number: int = 1) -> ValidatedResult[Sample]:
    """A validated failure with one error: error(number)."""
    return ValidatedResult.failure(error(number))


def typed_ok(value: Sample) -> TypedResult[Sample, str]:
    """A typed success, whose errors would be text."""
    return TypedResult.success(value)


def typed_failed[E](failure: E) -> TypedResult[Sample, E]:
    """A typed failure with an error."""
    return TypedResult.failure(failure)


async def later[T](value: T) -> T:
    """A value, once awaited."""
    return value


def pending_validated(
    result: ValidatedResult[Sample],
) -> PendingValidatedResult[Sample]:
    """A pending result that gives a result once awaited."""
    return PendingValidatedResult(later(result))


def pending_typed(result: TypedResult[Sample, str]) -> PendingTypedResult[Sample, str]:
    """A pending typed result that gives a result once awaited."""
    return PendingTypedResult(later(result))


class Seen:
    """What callbacks receive, in order. Its methods are the callbacks, so that a
    check passes them without closing over a variable of its loop."""

    def __init__(self) -> None:
        self.items: list[object] = []

    def add(self, value: object) -> None:
        self.items.append(value)

    def count(self, values: Sized) -> None:
        self.items.append(len(values))

    async def add_async(self, value: object) -> None:
        self.add(value)

    async def count_async(self, values: Sized) -> None:
        self.count(values)
