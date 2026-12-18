<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;
use Result\TypedResult;
use Result\ValidatedResult;

final class AcBind002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BIND_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_BIND_002;
        foreach (S::pairs() as [$u, $e]) {
            $calls = new Seen();
            $binder = static function (int|string $x) use ($calls, $u): ValidatedResult {
                $calls->add($x);
                return S::ok(S::sample($u));
            };
            $typedBinder = static function (int|string $x) use ($calls, $u): TypedResult {
                $calls->add($x);
                return TypedResult::success(S::sample($u));
            };
            $validated = S::failed()->bind($binder);
            S::expectThat($ac, $validated->isFailure() && $validated->validationResults() == [S::error()]);
            $typedError = S::sample($e);
            S::expectThat($ac, S::typedFailed($typedError)->bind($typedBinder) == S::typedFailed($typedError));
            S::expectThat($ac, $calls->items === []);
        }
    }
}
