<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\Samples as S;

final class AcMatch002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MATCH_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_MATCH_002;
        $success = Result::success()->matchAsync(static fn(): Future => S::later('success'), static fn(): Future => S::later('failure'));
        S::expectThat($ac, $success->await() === 'success');
        $failure = Result::failure()->matchAsync(static fn(): Future => S::later('success'), static fn(): Future => S::later('failure'));
        S::expectThat($ac, $failure->await() === 'failure');

        foreach (S::pairs() as [$t, $e]) {
            $value = S::sample($t);
            $later = static fn($v): Future => S::later($v);
            $failed = static fn(): Future => S::later('failure');
            S::expectThat($ac, S::ok($value)->matchAsync($later, $failed)->await() === $value);
            S::expectThat($ac, S::failed()->matchAsync($failed, $later)->await() == [S::error()]);
            S::expectThat($ac, S::typedOk($value)->matchAsync($later, $failed)->await() === $value);
            $typedError = S::sample($e);
            S::expectThat($ac, S::typedFailed($typedError)->matchAsync($failed, $later)->await() === $typedError);
        }
    }
}
