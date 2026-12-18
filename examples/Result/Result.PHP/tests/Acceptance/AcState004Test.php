<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\TypedResult;

final class AcState004Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_STATE_004->value)]
    public function check(): void
    {
        $ac = Ids::AC_STATE_004;
        foreach (S::KINDS as $e) {
            $error = S::sample($e);
            $failure = TypedResult::failure($error);
            S::expectThat($ac, $failure->isFailure() && $failure->error() === $error);
        }
    }
}
