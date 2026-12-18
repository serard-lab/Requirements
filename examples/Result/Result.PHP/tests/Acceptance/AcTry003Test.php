<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\ArgumentException;
use Result\Tests\InvalidOperationException;
use Result\Tests\Samples as S;
use Result\TypedResult;

final class AcTry003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TRY_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_TRY_003;
        $other = new ArgumentException('unexpected');
        $fail = static fn(): never => throw $other;
        S::expectThat($ac, S::thrown(static fn(): TypedResult => Result::fromTry(InvalidOperationException::class, $fail)) === $other);
    }
}
