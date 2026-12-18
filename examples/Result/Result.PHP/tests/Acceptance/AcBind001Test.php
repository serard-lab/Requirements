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

final class AcBind001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_BIND_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_BIND_001;
        foreach (S::pairs() as [$t, $u]) {
            $value = S::sample($t);
            $following = S::ok(S::sample($u, 7));
            $stop = S::failed(2);
            S::expectThat($ac, S::ok($value)->bind(static fn(): ValidatedResult => $following) === $following);
            S::expectThat($ac, S::ok($value)->bind(static fn(): ValidatedResult => $stop) === $stop);
            $received = new Seen();
            S::ok($value)->bind(static function (int|string $x) use ($received, $following): ValidatedResult {
                $received->add($x);
                return $following;
            });
            S::expectThat($ac, $received->items === [$value]);

            $typed = S::typedOk($value);
            S::expectThat($ac, $typed->bind(static fn(): TypedResult => S::typedOk(S::sample($u, 7))) == S::typedOk(S::sample($u, 7)));
            S::expectThat($ac, $typed->bind(static fn(): TypedResult => S::typedFailed('stop')) == S::typedFailed('stop'));
        }
    }
}
