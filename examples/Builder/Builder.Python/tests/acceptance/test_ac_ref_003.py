import pytest
from builder import Reference
from builder_requirements.ids_g import AC_REF_003
from samples import KINDS, Kind, Sample, expect_that, sample, thrown


@pytest.mark.rac(AC_REF_003.id)
def test_ac_ref_003() -> None:
    def check(t: Kind) -> None:
        value = sample(t)
        references: list[Reference[Sample]] = [
            Reference.with_reference(value),
            Reference.resolved_to(value),
        ]
        for reference in references:
            expect_that(
                AC_REF_003, reference.is_resolved and reference.resolved() == value
            )
            expect_that(
                AC_REF_003, isinstance(thrown(reference.resolve, value), RuntimeError)
            )

    for t in KINDS:
        check(t)
