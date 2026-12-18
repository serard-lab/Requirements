<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;

final class AcMap003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MAP_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_MAP_003;
        foreach (S::pairs() as [$t, $u]) {
            $mapper = static fn(int|string $value): int|string => S::sample($u, S::length($value));
            $mapperAsync = static fn(int|string $value): Future => S::later($mapper($value));
            foreach ([S::ok(S::sample($t)), S::failed()] as $validated) {
                S::expectThat($ac, $validated->mapAsync($mapperAsync)->await() == $validated->map($mapper));
            }
            foreach ([S::typedOk(S::sample($t)), S::typedFailed('e')] as $typed) {
                S::expectThat($ac, $typed->mapAsync($mapperAsync)->await() == $typed->map($mapper));
            }
        }
    }
}
