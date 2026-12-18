import asyncio

import pytest
from builder import ValidationResult
from builder_requirements.ids_g import AC_VALID_002
from result import ValidatedResult, ValidationError
from samples import ProbeBuilder, expect_that, members, messages


@pytest.mark.rac(AC_VALID_002.id)
def test_ac_valid_002() -> None:
    asyncio.run(_check())


async def _check() -> None:
    async def validate() -> ValidatedResult[ValidationResult]:
        return ValidatedResult.failure(
            ValidationError("validate step failed", ["Source"])
        )

    builder = ProbeBuilder()
    builder.on_validate = validate
    built = await builder.build_async()
    expect_that(
        AC_VALID_002,
        built.is_failure
        and messages(built.validation_result) == ["validate step failed"],
    )
    expect_that(
        AC_VALID_002,
        members(built.validation_result) == ["Source"] and builder.instantiations == 0,
    )
