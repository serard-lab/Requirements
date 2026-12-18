<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\TypedResult;
use Result\ValidatedResult;

final class AcBind005Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BIND_005->value)]
    public function check(): void
    {
        $ac = Ids::AC_BIND_005;
        foreach (S::KINDS as $t) {
            $f = static fn(int|string $x): ValidatedResult => S::length($x) % 2 === 0
                ? ValidatedResult::success("f{$x}")
                : ValidatedResult::failure(S::error(5));
            $g = static fn(string $y): ValidatedResult => strlen($y) > 3
                ? ValidatedResult::success(strlen($y))
                : ValidatedResult::failure(S::error(6));
            $unit = static fn(int|string $x): ValidatedResult => ValidatedResult::success($x);
            $composed = static fn(int|string $x): ValidatedResult => $f($x)->bind($g);
            foreach ([1, 10, 100, 1000] as $number) {
                $value = S::sample($t, $number);
                S::expectThat($ac, S::ok($value)->bind($f) == $f($value));
            }
            foreach ([S::ok(S::sample($t, 1)), S::ok(S::sample($t, 10)), S::failed()] as $validated) {
                S::expectThat($ac, $validated->bind($unit) == $validated);
                S::expectThat($ac, $validated->bind($f)->bind($g) == $validated->bind($composed));
            }

            $tf = static fn(int|string $x): TypedResult => S::length($x) % 2 === 0
                ? TypedResult::success("f{$x}")
                : TypedResult::failure('odd');
            $tg = static fn(string $y): TypedResult => strlen($y) > 3
                ? TypedResult::success(strlen($y))
                : TypedResult::failure('short');
            $typedUnit = static fn(int|string $x): TypedResult => TypedResult::success($x);
            $typedComposed = static fn(int|string $x): TypedResult => $tf($x)->bind($tg);
            foreach ([1, 10, 100, 1000] as $number) {
                $value = S::sample($t, $number);
                S::expectThat($ac, S::typedOk($value)->bind($tf) == $tf($value));
            }
            foreach ([S::typedOk(S::sample($t, 1)), S::typedOk(S::sample($t, 10)), S::typedFailed('e')] as $typed) {
                S::expectThat($ac, $typed->bind($typedUnit) == $typed);
                S::expectThat($ac, $typed->bind($tf)->bind($tg) == $typed->bind($typedComposed));
            }
        }
    }
}
