import pytest
from builder import Reference
from builder_requirements.ids_g import AC_REF_002
from samples import KINDS, Kind, Sample, expect_that, sample, thrown


@pytest.mark.rac(AC_REF_002.id)
def test_ac_ref_002() -> None:
    def check(t: Kind) -> None:
        reference = Reference[Sample]()
        value = sample(t, 1)
        expect_that(AC_REF_002, reference.resolve(value) is reference)
        expect_that(
            AC_REF_002, reference.is_resolved and reference.try_resolved() == value
        )
        expect_that(AC_REF_002, reference.resolved() == value)
        again = thrown(reference.resolve, sample(t, 2))
        expect_that(
            AC_REF_002,
            isinstance(again, RuntimeError)
            and str(again) == "Reference already resolved.",
        )
        expect_that(AC_REF_002, reference.resolved() == value)
        # C#'s ArgumentNullException is a TypeError: a reference cannot hold None.
        expect_that(
            AC_REF_002,
            isinstance(thrown(Reference[Sample | None]().resolve, None), TypeError),
        )

    for t in KINDS:
        check(t)
