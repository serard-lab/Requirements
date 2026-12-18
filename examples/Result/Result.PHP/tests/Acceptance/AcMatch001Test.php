<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\Samples as S;

final class AcMatch001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MATCH_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_MATCH_001;
        S::expectThat($ac, Result::success()->match(static fn(): string => 'success', static fn(): string => 'failure') === 'success');
        S::expectThat($ac, Result::failure()->match(static fn(): string => 'success', static fn(): string => 'failure') === 'failure');

        foreach (S::pairs() as [$t, $e]) {
            $value = S::sample($t);
            S::expectThat($ac, S::ok($value)->match(static fn($v) => $v, static fn(): string => 'failure') === $value);
            $received = S::failed()->match(static fn(): array => [], static fn(array $errors): array => $errors);
            S::expectThat($ac, $received == [S::error()]);
            S::expectThat($ac, S::typedOk($value)->match(static fn($v) => $v, static fn(): string => 'failure') === $value);
            $typedError = S::sample($e);
            S::expectThat($ac, S::typedFailed($typedError)->match(static fn(): string => 'success', static fn($x) => $x) === $typedError);
        }
    }
}
