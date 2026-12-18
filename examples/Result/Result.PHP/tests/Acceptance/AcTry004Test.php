<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\ArgumentException;
use Result\Tests\InvalidOperationException;
use Result\Tests\Samples as S;
use Result\TypedResult;

use function Amp\async;
use function Amp\delay;

final class AcTry004Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TRY_004->value)]
    public function check(): void
    {
        $ac = Ids::AC_TRY_004;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            $success = Result::fromTryAsync(InvalidOperationException::class, static fn(): Future => S::later($value));
            S::expectThat($ac, $success->await() == TypedResult::success($value));
            $raised = new InvalidOperationException('boom');
            $failure = Result::fromTryAsync(InvalidOperationException::class, static fn(): Future => async(static fn(): never => throw $raised));
            S::expectThat($ac, $failure->await()->error() === $raised);
            $other = new ArgumentException('unexpected');
            $failOtherwise = static fn(): Future => async(static function () use ($other): never {
                delay(0);
                throw $other;
            });
            $caught = S::thrown(static fn(): TypedResult => Result::fromTryAsync(InvalidOperationException::class, $failOtherwise)->await());
            S::expectThat($ac, $caught === $other);
        }
    }
}
