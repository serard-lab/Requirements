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

final class AcRecover001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_RECOVER_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_RECOVER_001;
        foreach (S::pairs() as [$t, $e]) {
            $fallback = S::sample($t, 7);
            $seen = new Seen();
            $recovery = static function (array $errors) use ($seen, $fallback): int|string {
                $seen->add($errors);
                return $fallback;
            };
            S::expectThat($ac, S::failed()->recover($recovery) == S::ok($fallback));
            S::expectThat($ac, $seen->items == [[S::error()]]);
            $success = S::ok(S::sample($t));
            S::expectThat($ac, $success->recover($recovery) === $success && count($seen->items) === 1);

            $typedError = S::sample($e);
            $typedSeen = new Seen();
            $typedRecovery = static function (int|string $x) use ($typedSeen, $fallback): int|string {
                $typedSeen->add($x);
                return $fallback;
            };
            S::expectThat($ac, S::typedFailed($typedError)->recover($typedRecovery) == TypedResult::success($fallback));
            $typedSuccess = TypedResult::success(S::sample($t));
            S::expectThat($ac, $typedSuccess->recover($typedRecovery) === $typedSuccess);
            S::expectThat($ac, $typedSeen->items === [$typedError]);
        }
    }
}
