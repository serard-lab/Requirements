<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\TypedResult;

final class AcMap001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MAP_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_MAP_001;
        foreach (S::pairs() as [$t, $u]) {
            $expected = S::sample($u, 84);
            $validated = S::ok(S::sample($t))->map(static fn(): int|string => $expected);
            S::expectThat($ac, $validated->isSuccess() && $validated->value() === $expected);
            $typed = S::typedOk(S::sample($t))->map(static fn(): int|string => $expected);
            S::expectThat($ac, $typed == TypedResult::success($expected));
        }
    }
}
