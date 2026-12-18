"""Immutable results that replace exceptions and null with explicit, composable success and failure values."""

from .i_result import IResult
from .pending_typed_result import PendingTypedResult
from .pending_validated_result import PendingValidatedResult
from .result import Result
from .typed_result import TypedResult
from .validated_result import ValidatedResult
from .validation_error import ValidationError

__all__ = [
    "IResult",
    "PendingTypedResult",
    "PendingValidatedResult",
    "Result",
    "TypedResult",
    "ValidatedResult",
    "ValidationError",
]
