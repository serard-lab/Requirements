import pytest
from result import TypedResult
from result_requirements.ids_g import AC_MAP_001
from samples import Kind, every_kind, expect_that, ok, sample, typed_ok


@pytest.mark.rac(AC_MAP_001.id)
def test_ac_map_001() -> None:
    def check(t: Kind, u: Kind) -> None:
        expected = sample(u, 84)
        validated = ok(sample(t)).map(lambda _: expected)
        expect_that(AC_MAP_001, validated.is_success and validated.value == expected)
        typed = typed_ok(sample(t)).map(lambda _: expected)
        expect_that(AC_MAP_001, typed == TypedResult.success(expected))

    for t, u in every_kind(2):
        check(t, u)
