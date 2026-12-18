<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use Amp\Future;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\TypedResult;
use Result\ValidatedResult;

final class AcBind003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BIND_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_BIND_003;
        foreach (S::KINDS as $t) {
            $binder = static fn(int|string $value): ValidatedResult => S::length($value) > 2
                ? ValidatedResult::success(S::length($value))
                : ValidatedResult::failure(S::error(3));
            $binderAsync = static fn(int|string $value): Future => S::later($binder($value));
            $typedBinder = static fn(int|string $value): TypedResult => S::length($value) > 2
                ? TypedResult::success(S::length($value))
                : TypedResult::failure('short');
            $typedBinderAsync = static fn(int|string $value): Future => S::later($typedBinder($value));
            foreach ([S::ok(S::sample($t, 1)), S::ok(S::sample($t, 1000)), S::failed()] as $validated) {
                S::expectThat($ac, $validated->then($binder) == $validated->bind($binder));
                S::expectThat($ac, $validated->thenAsync($binderAsync)->await() == $validated->bind($binder));
            }
            foreach ([S::typedOk(S::sample($t, 1)), S::typedOk(S::sample($t, 1000)), S::typedFailed('e')] as $typed) {
                S::expectThat($ac, $typed->then($typedBinder) == $typed->bind($typedBinder));
                S::expectThat($ac, $typed->thenAsync($typedBinderAsync)->await() == $typed->bind($typedBinder));
            }
        }
    }
}
