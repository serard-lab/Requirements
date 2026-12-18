"""What the tests of the criteria share: samples, builders and the check itself."""

import asyncio
from asyncio import Event
from collections.abc import Awaitable, Callable, Iterable, Iterator
from itertools import product
from typing import Literal, override

from builder import (
    AbstractBuilder,
    AbstractResultBuilder,
    MemberName,
    Reference,
    ValidationResult,
    VisitedObjects,
)
from builder_requirements.ids_g import Criterion
from result import TypedResult, ValidatedResult, ValidationError
from targets import Account, InvalidOperation, Label
from targets_builder_g import AccountBuilder, LabelBuilder, ProductBuilder

# ---- Checks ----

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
    [Domain] gives them."""
    return product(KINDS, repeat=count)


def expect_that(criterion: Criterion, condition: bool) -> None:
    """Fails the criterion's test, with its message, when a condition is false."""
    assert condition, criterion.failure


def thrown[*Ts](action: Callable[[*Ts], object], *arguments: *Ts) -> Exception | None:
    """What an action raises with its arguments, or None when it returns. The
    arguments save a check the lambdas that would close over its variables."""
    try:
        action(*arguments)
    except Exception as caught:  # noqa: BLE001 - the checks read whatever is raised.
        return caught
    return None


async def rejected(
    action: Callable[[], Awaitable[object]],
) -> Exception | asyncio.CancelledError | None:
    """What an awaited action raises, or None when it returns. A cancelled build
    raises asyncio.CancelledError, which is no Exception, so it is caught too."""
    try:
        await action()
    except (Exception, asyncio.CancelledError) as caught:  # noqa: BLE001 - the checks read whatever is raised.
        return caught
    return None


def messages(error: ValidationError | None) -> list[str]:
    """The messages of a validation error, which joins them with "; "."""
    if error is None or error.error_message is None:
        return []
    return error.error_message.split("; ")


def members(error: ValidationError | None) -> list[str]:
    return [] if error is None else list(error.member_names)


def same(actual: Iterable[str], *expected: str) -> bool:
    """The same strings, in any order: a validation does not order its members."""
    return sorted(actual) == sorted(expected)


async def delay(seconds: float, cancellation_token: Event | None = None) -> None:
    """Waits, or raises asyncio.CancelledError when the event is set first."""
    if cancellation_token is None:
        await asyncio.sleep(seconds)
        return
    try:
        await asyncio.wait_for(cancellation_token.wait(), seconds)
    except TimeoutError:
        return
    raise asyncio.CancelledError("The build was cancelled.")


# ---- Builders that the criteria use ----

type Instantiate = Callable[
    [Reference[str], VisitedObjects, Event | None],
    Awaitable[ValidatedResult[Reference[str]]],
]


class ProbeBuilder(AbstractBuilder[str]):
    """A builder of strings whose hooks the criteria choose, and which records the
    calls to them."""

    def __init__(self) -> None:
        super().__init__()
        self.calls: list[str] = []
        self.on_validate: (
            Callable[[], Awaitable[ValidatedResult[ValidationResult]]] | None
        ) = None
        self.on_instantiate: Instantiate | None = None

    @property
    def validations(self) -> int:
        return self.calls.count("validate")

    @property
    def instantiations(self) -> int:
        return self.calls.count("instantiate")

    @override
    def _build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> Exception:
        return InvalidOperation("probe")

    @override
    async def _instantiate(
        self,
        reference: Reference[str],
        visited_objects: VisitedObjects,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[str]]:
        self.calls.append("instantiate")
        if self.on_instantiate is not None:
            return await self.on_instantiate(
                reference, visited_objects, cancellation_token
            )
        await delay(0.02, cancellation_token)
        return ValidatedResult.success(reference.resolve("made"))

    @override
    async def _validate_async(
        self, cancellation_token: Event | None = None
    ) -> ValidatedResult[ValidationResult]:
        self.calls.append("validate")
        if self.on_validate is not None:
            return await self.on_validate()
        return ValidatedResult.success(ValidationResult())

    @staticmethod
    async def invalid(*errors: str) -> ValidatedResult[ValidationResult]:
        """A validation that holds one error per message, all about the member name
        of the probe."""
        validation = ValidationResult()
        for message in errors:
            validation.add_error(MemberName("name", ProbeBuilder), Exception(message))
        return ValidatedResult.success(validation)


class TypedProbeBuilder(AbstractResultBuilder[str, InvalidOperation]):
    """A builder of strings that fails with InvalidOperation in typed mode."""

    def __init__(self, *errors: str) -> None:
        super().__init__()
        self._errors = errors
        self.instantiations = 0

    def untyped_exception(
        self, validation: ValidatedResult[ValidationResult]
    ) -> Exception:
        return self._build_exception(validation)

    @override
    def _typed_build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> InvalidOperation:
        return InvalidOperation(
            validation_result.value_or_throw().to_validation_error().error_message
        )

    @override
    async def _instantiate_async(
        self, cancellation_token: Event | None = None
    ) -> TypedResult[str, InvalidOperation]:
        self.instantiations += 1
        return TypedResult.success("typed")

    @override
    async def _instantiate(
        self,
        reference: Reference[str],
        visited_objects: VisitedObjects,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[str]]:
        return ValidatedResult.success(reference.resolve("untyped"))

    @override
    async def _validate_async(
        self, cancellation_token: Event | None = None
    ) -> ValidatedResult[ValidationResult]:
        validation = ValidationResult()
        for message in self._errors:
            validation.add_error(
                MemberName("name", TypedProbeBuilder), Exception(message)
            )
        return ValidatedResult.success(validation)


class Item:
    """An item of the collections. It defines no equality, so == compares items by
    identity: an equal item is another item."""

    def __init__(self, name: str) -> None:
        self.name = name


class ItemBuilder(AbstractBuilder[Item]):
    def __init__(self) -> None:
        super().__init__()
        self._name: str | None = None
        self._invalid = False
        self.instantiations = 0

    def with_name(self, value: str) -> ItemBuilder:
        self._name = value
        return self

    def invalid(self) -> ItemBuilder:
        self._invalid = True
        return self

    @override
    def _build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> Exception:
        return InvalidOperation("item")

    @override
    async def _instantiate(
        self,
        reference: Reference[Item],
        visited_objects: VisitedObjects,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[Item]]:
        self.instantiations += 1
        return ValidatedResult.success(reference.resolve(Item(self._name or "default")))

    @override
    async def _validate_async(
        self, cancellation_token: Event | None = None
    ) -> ValidatedResult[ValidationResult]:
        validation = ValidationResult()
        if self._invalid:
            validation.add_error(
                MemberName("name", ItemBuilder), Exception("invalid item")
            )
        return ValidatedResult.success(validation)


class Team:
    """A team and its members, which refer to their team."""

    def __init__(self, name: str) -> None:
        self.name = name
        self.members: list[Member] = []


class Member:
    def __init__(self, name: str) -> None:
        self.name = name
        self.team: Team | None = None


class TeamBuilder(AbstractBuilder[Team]):
    def __init__(self, name: str, *members: str) -> None:
        super().__init__()
        self._name = name
        self._members = members

    @override
    def _build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> Exception:
        return InvalidOperation("team")

    @override
    async def _instantiate(
        self,
        reference: Reference[Team],
        visited_objects: VisitedObjects,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[Team]]:
        team = Team(self._name)
        reference.resolve(team)
        for name in self._members:
            built = await MemberBuilder(name, self).build_async(
                visited_objects, cancellation_token
            )
            if built.is_failure:
                return ValidatedResult.failure(built.validation_results[0])
            team.members.append(built.value_or_throw().resolved())
        return ValidatedResult.success(reference)

    @override
    async def _validate_async(
        self, cancellation_token: Event | None = None
    ) -> ValidatedResult[ValidationResult]:
        return ValidatedResult.success(ValidationResult())


class MemberBuilder(AbstractBuilder[Member]):
    def __init__(self, name: str, team: TeamBuilder) -> None:
        super().__init__()
        self._name = name
        self._team = team

    @override
    def _build_exception(
        self, validation_result: ValidatedResult[ValidationResult]
    ) -> Exception:
        return InvalidOperation("member")

    @override
    async def _instantiate(
        self,
        reference: Reference[Member],
        visited_objects: VisitedObjects,
        cancellation_token: Event | None = None,
    ) -> ValidatedResult[Reference[Member]]:
        member = Member(self._name)
        reference.resolve(member)
        built = await self._team.build_async(visited_objects, cancellation_token)
        if built.is_failure:
            return ValidatedResult.failure(built.validation_results[0])
        member.team = built.value_or_throw().resolved()
        return ValidatedResult.success(reference)

    @override
    async def _validate_async(
        self, cancellation_token: Event | None = None
    ) -> ValidatedResult[ValidationResult]:
        return ValidatedResult.success(ValidationResult())


# ---- Subclasses of generated builders, as Builder.Targets.cs declares them ----


class UpperLabelBuilder(LabelBuilder):
    """Makes the label with its text in capitals."""

    @override
    def _create_instance(self) -> Label:
        label = Label()
        if self._text is not None:
            label.text = self._text.upper()
        return label


class StrictAccountBuilder(AccountBuilder):
    """The typed instantiation, which builder-gen leaves to the developer, with a
    hook that requires an owner."""

    @override
    async def _instantiate_async(
        self, cancellation_token: Event | None = None
    ) -> TypedResult[Account, InvalidOperation]:
        return TypedResult.success(self._create_instance())

    @override
    def _validate_owner(self, value: str | None, /) -> Iterable[Exception] | None:
        return [Exception("Owner is required.")] if value is None else None


class StrictProductBuilder(ProductBuilder):
    """A product builder whose hooks reject a missing name, a negative price and
    empty tags."""

    @override
    def _validate_name(self, value: str | None, /) -> Iterable[Exception] | None:
        return [Exception("Name is required.")] if value is None else None

    @override
    def _validate_price(self, value: float | None, /) -> Iterable[Exception] | None:
        if value is not None and value < 0:
            return [Exception("Price is negative."), Exception("Prices start at 0.")]
        return None

    @override
    def _validate_tags_item(
        self, item: str, index: int, /
    ) -> Iterable[Exception] | None:
        return [Exception(f"Tag {index} is empty.")] if not item else None
