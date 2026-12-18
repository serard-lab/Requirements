<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;

final class AcValue002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_VALUE_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_VALUE_002;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            $fallback = S::sample($t, 7);
            S::expectThat($ac, S::ok($value)->valueOrDefault($fallback) === $value);
            S::expectThat($ac, S::failed()->valueOrDefault($fallback) === $fallback);
            S::expectThat($ac, S::typedOk($value)->valueOrDefault($fallback) === $value);
            S::expectThat($ac, S::typedFailed('e')->valueOrDefault($fallback) === $fallback);
        }
    }
}
