import asyncio

import pytest
from builder import ValidationResult
from builder_requirements.ids_g import AC_VALID_003
from result import ValidatedResult
from samples import ProbeBuilder, expect_that


@pytest.mark.rac(AC_VALID_003.id)
def test_ac_valid_003() -> None:
    asyncio.run(_check())


async def _check() -> None:
    valid = False

    async def validate() -> ValidatedResult[ValidationResult]:
        if valid:
            return ValidatedResult.success(ValidationResult())
        return await ProbeBuilder.invalid("not yet")

    builder = ProbeBuilder()
    builder.on_validate = validate
    expect_that(AC_VALID_003, (await builder.build_async()).is_failure)
    valid = True
    built = await builder.build_async()
    expect_that(
        AC_VALID_003, built.is_success and built.value_or_throw().resolved() == "made"
    )
    expect_that(AC_VALID_003, builder.validations == 2 and builder.instantiations == 1)
