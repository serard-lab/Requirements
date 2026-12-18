import pytest
from builder import Reference, ReferenceNotResolvedException
from builder_requirements.ids_g import AC_REF_001
from samples import KINDS, Sample, expect_that, thrown


@pytest.mark.rac(AC_REF_001.id)
def test_ac_ref_001() -> None:
    def check() -> None:
        references: list[Reference[Sample]] = [Reference(), Reference.unresolved()]
        for reference in references:
            expect_that(AC_REF_001, not reference.is_resolved)
            expect_that(AC_REF_001, reference.try_resolved() is None)
            caught = thrown(reference.resolved)
            expect_that(
                AC_REF_001,
                isinstance(caught, ReferenceNotResolvedException)
                and str(caught) == "Reference not resolved.",
            )
        expect_that(
            AC_REF_001, Reference[Sample].unresolved() != Reference[Sample].unresolved()
        )

    for _ in KINDS:
        check()
