<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\PendingValidatedResult;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;
use Result\ValidatedResult;

final class AcPipe001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_PIPE_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_PIPE_001;
        foreach (S::KINDS as $t) {
            $mapper = static fn(int|string $value): int => S::length($value);
            $mapperAsync = static fn(int|string $value): Future => S::later($mapper($value));
            $binder = static fn(int|string $value): ValidatedResult => S::length($value) > 2
                ? ValidatedResult::success(1)
                : ValidatedResult::failure(S::error(3));
            $binderAsync = static fn(int|string $value): Future => S::later($binder($value));
            $recovery = static fn(array $errors): int|string => S::sample($t, count($errors) + 10);
            $describe = static fn(int|string $value): string => "ok {$value}";
            $describeErrors = static fn(array $errors): string => 'failed ' . count($errors);

            foreach ([S::ok(S::sample($t, 1)), S::ok(S::sample($t, 1000)), S::failed()] as $validated) {
                $pending = static fn(): PendingValidatedResult => S::pendingValidated($validated);
                S::expectThat($ac, $pending()->mapAsync($mapper)->await() == $validated->map($mapper));
                S::expectThat($ac, $pending()->mapAwaitAsync($mapperAsync)->await() == $validated->map($mapper));
                S::expectThat($ac, $pending()->bindAsync($binder)->await() == $validated->bind($binder));
                S::expectThat($ac, $pending()->bindAwaitAsync($binderAsync)->await() == $validated->bind($binder));
                S::expectThat($ac, $pending()->thenAsync($binder)->await() == $validated->bind($binder));
                S::expectThat($ac, $pending()->recoverAsync($recovery)->await() == $validated->recover($recovery));
                $now = new Seen();
                $later = new Seen();
                $expected = $validated->tap($now->add(...))->tapError($now->count(...));
                $actual = $pending()->tapAsync($later->add(...))->tapErrorAsync($later->count(...))->await();
                S::expectThat($ac, $actual == $expected && $now->items === $later->items);
                $described = $pending()->matchAsync($describe, $describeErrors)->await();
                S::expectThat($ac, $described === $validated->match($describe, $describeErrors));
            }
        }
    }
}
