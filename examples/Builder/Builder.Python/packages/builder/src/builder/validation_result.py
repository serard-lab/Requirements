from collections.abc import Iterable

from result import ValidationError

from .member_name import MemberName


class ValidationResult:
    """The errors of a validation, by member.

    Each member keeps its errors in the order they came in. A member without errors
    still makes the validation fail.
    """

    __slots__ = ("_errors",)

    def __init__(self) -> None:
        self._errors: dict[MemberName, list[Exception]] = {}

    @property
    def is_success(self) -> bool:
        return not self._errors

    def add_error(self, member_name: MemberName, exception: Exception) -> None:
        """BUILDER:OP-ADD-ERROR

        Raises:
            TypeError: When the error is None.
        """
        if exception is None:
            raise TypeError("exception must not be None.")
        self._errors.setdefault(member_name, []).append(exception)

    def add_errors(
        self, member_name: MemberName, exceptions: Iterable[Exception]
    ) -> None:
        """BUILDER:OP-ADD-ERRORS

        Marks the member even when the list is empty. None items are skipped.

        Raises:
            TypeError: When the list is None.
        """
        if exceptions is None:
            raise TypeError("exceptions must not be None.")
        errors = self._errors.setdefault(member_name, [])
        errors.extend(exception for exception in exceptions if exception is not None)

    def add_error_pairs(self, errors: Iterable[tuple[MemberName, Exception]]) -> None:
        """BUILDER:OP-ADD-ERROR-PAIRS

        Raises:
            TypeError: When the list is None.
        """
        if errors is None:
            raise TypeError("errors must not be None.")
        for member_name, exception in errors:
            self.add_error(member_name, exception)

    def to_validation_error(self) -> ValidationError:
        """BUILDER:OP-TO-VALIDATION-ERROR

        One error with every message, joined with "; ", and every member, as
        Class.name. Without a message, the message is "Validation failed.".
        """
        messages = [str(error) for errors in self._errors.values() for error in errors]
        return ValidationError(
            "; ".join(messages) if messages else "Validation failed.",
            [str(member_name) for member_name in self._errors],
        )
