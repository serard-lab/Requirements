<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\Samples as S;
use Result\TypedResult;

final class AcState005Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_STATE_005->value)]
    public function check(): void
    {
        $ac = Ids::AC_STATE_005;
        // == compares two objects of a class property by property, as C# compares records.
        S::expectThat($ac, Result::success() == Result::success() && Result::failure() == Result::failure());
        S::expectThat($ac, Result::success() != Result::failure());
        // PHP has no hash codes: array_unique compares the results with ==.
        S::expectThat($ac, count(array_unique([Result::success(), Result::failure(), Result::success()], SORT_REGULAR)) === 2);

        foreach (S::KINDS as $t) {
            S::expectThat($ac, S::typedOk(S::sample($t, 1)) == S::typedOk(S::sample($t, 1)));
            S::expectThat($ac, S::typedOk(S::sample($t, 1)) != S::typedOk(S::sample($t, 2)));
            S::expectThat($ac, S::typedFailed('e') == TypedResult::failure('e'));
            S::expectThat($ac, S::typedFailed('e1') != S::typedFailed('e2'));
            S::expectThat($ac, S::typedOk(S::sample($t, 1)) != S::typedFailed('e'));
            $typed = [S::typedOk(S::sample($t, 1)), S::typedOk(S::sample($t, 1)), S::typedOk(S::sample($t, 2))];
            S::expectThat($ac, count(array_unique($typed, SORT_REGULAR)) === 2);
        }
    }
}
