<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;
use Result\ValidationError;

final class AcEnsure003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_ENSURE_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_ENSURE_003;
        $calls = new Seen();
        $predicate = static function (int|string $value) use ($calls): bool {
            $calls->add($value);
            return false;
        };
        $failure = S::failed();
        S::expectThat($ac, $failure->ensure($predicate, static fn(): ValidationError => S::error(9)) === $failure);
        S::expectThat($ac, $failure->ensureFromValue($predicate, static fn(): ValidationError => S::error(9)) === $failure);
        S::expectThat($ac, $calls->items === []);
    }
}
