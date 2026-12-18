<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;

final class AcMap002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_MAP_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_MAP_002;
        foreach (S::pairs() as [$u, $e]) {
            $calls = new Seen();
            $mapper = static function (int|string $value) use ($calls, $u): int|string {
                $calls->add($value);
                return S::sample($u);
            };
            $validated = S::failed()->map($mapper);
            S::expectThat($ac, $validated->isFailure() && $validated->validationResults() == [S::error()]);
            $typedError = S::sample($e);
            S::expectThat($ac, S::typedFailed($typedError)->map($mapper) == S::typedFailed($typedError));
            S::expectThat($ac, $calls->items === []);
        }
    }
}
