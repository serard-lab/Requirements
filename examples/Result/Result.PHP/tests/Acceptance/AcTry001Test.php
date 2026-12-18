<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\InvalidOperationException;
use Result\Tests\Samples as S;
use Result\TypedResult;

final class AcTry001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TRY_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_TRY_001;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            $result = Result::fromTry(InvalidOperationException::class, static fn(): int|string => $value);
            S::expectThat($ac, $result == TypedResult::success($value));
        }
    }
}
