<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;

final class AcMap004Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MAP_004->value)]
    public function check(): void
    {
        $ac = Ids::AC_MAP_004;
        foreach (S::triples() as [$t, $u, $v]) {
            $f = static fn(int|string $x): int|string => S::sample($u, S::length($x) + 1);
            $g = static fn(int|string $y): int|string => S::sample($v, S::length($y) + 2);
            $identity = static fn(int|string $x): int|string => $x;
            $composed = static fn(int|string $x): int|string => $g($f($x));
            foreach ([S::ok(S::sample($t)), S::failed()] as $validated) {
                S::expectThat($ac, $validated->map($identity) == $validated);
                S::expectThat($ac, $validated->map($f)->map($g) == $validated->map($composed));
            }
            foreach ([S::typedOk(S::sample($t)), S::typedFailed('e')] as $typed) {
                S::expectThat($ac, $typed->map($identity) == $typed);
                S::expectThat($ac, $typed->map($f)->map($g) == $typed->map($composed));
            }
        }
    }
}
