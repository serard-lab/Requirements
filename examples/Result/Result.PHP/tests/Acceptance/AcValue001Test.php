<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\InvalidOperationException;
use Result\Tests\Samples as S;

final class AcValue001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_VALUE_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_VALUE_001;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            S::expectThat($ac, S::ok($value)->valueOrThrow() === $value);
            S::expectThat($ac, S::typedOk($value)->valueOrThrow() === $value);
            // C# throws an InvalidOperationException, which is a LogicException here.
            $caught = S::thrown(static fn(): mixed => S::failed()->valueOrThrow());
            S::expectThat($ac, $caught instanceof \LogicException && $caught->getMessage() === 'Cannot get value from a failed result.');
            // The message of a typed failure names its error.
            $cause = new \UnexpectedValueException('boom');
            $caught = S::thrown(static fn(): mixed => S::typedFailed($cause)->valueOrThrow());
            S::expectThat($ac, $caught instanceof \LogicException && str_contains($caught->getMessage(), 'boom'));
        }
    }
}
