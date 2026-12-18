<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\PendingTypedResult;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;
use Result\TypedResult;

final class AcPipe002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_PIPE_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_PIPE_002;
        foreach (S::KINDS as $t) {
            $mapper = static fn(int|string $value): int => S::length($value);
            $mapperAsync = static fn(int|string $value): Future => S::later($mapper($value));
            $binder = static fn(int|string $value): TypedResult => S::length($value) > 2
                ? TypedResult::success(1)
                : TypedResult::failure('short');
            $binderAsync = static fn(int|string $value): Future => S::later($binder($value));
            $recovery = static fn(string $failure): int|string => S::sample($t, strlen($failure) + 10);
            $describe = static fn(int|string $value): string => "ok {$value}";
            $describeError = static fn(string $failure): string => "failed {$failure}";

            foreach ([S::typedOk(S::sample($t, 1)), S::typedOk(S::sample($t, 1000)), S::typedFailed('e')] as $typed) {
                $pending = static fn(): PendingTypedResult => S::pendingTyped($typed);
                S::expectThat($ac, $pending()->mapAsync($mapper)->await() == $typed->map($mapper));
                S::expectThat($ac, $pending()->mapAwaitAsync($mapperAsync)->await() == $typed->map($mapper));
                S::expectThat($ac, $pending()->bindAsync($binder)->await() == $typed->bind($binder));
                S::expectThat($ac, $pending()->bindAwaitAsync($binderAsync)->await() == $typed->bind($binder));
                S::expectThat($ac, $pending()->thenAsync($binder)->await() == $typed->bind($binder));
                S::expectThat($ac, $pending()->recoverAsync($recovery)->await() == $typed->recover($recovery));
                $now = new Seen();
                $later = new Seen();
                $expected = $typed->tap($now->add(...))->tapError($now->add(...));
                $actual = $pending()->tapAsync($later->add(...))->tapErrorAsync($later->add(...))->await();
                S::expectThat($ac, $actual == $expected && $now->items === $later->items);
                $described = $pending()->matchAsync($describe, $describeError)->await();
                S::expectThat($ac, $described === $typed->match($describe, $describeError));
            }
        }
    }
}
