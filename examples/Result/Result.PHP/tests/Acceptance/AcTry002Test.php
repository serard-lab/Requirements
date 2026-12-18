<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\InvalidOperationException;
use Result\Tests\ObjectDisposedException;
use Result\Tests\Samples as S;

final class AcTry002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TRY_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_TRY_002;
        $raised = new InvalidOperationException('boom');
        $failure = Result::fromTry(InvalidOperationException::class, static fn(): never => throw $raised);
        S::expectThat($ac, $failure->isFailure() && $failure->error() === $raised);
        // A subclass of the expected error is expected too.
        $subclass = new ObjectDisposedException('gone');
        $disposed = Result::fromTry(InvalidOperationException::class, static fn(): never => throw $subclass);
        S::expectThat($ac, $disposed->error() === $subclass);
    }
}
