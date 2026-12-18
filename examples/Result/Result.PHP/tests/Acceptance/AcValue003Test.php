<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\Tests\Seen;

final class AcValue003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_VALUE_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_VALUE_003;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            $seen = new Seen();
            $fallback = static function (array $errors) use ($seen, $t): int|string {
                $seen->add(count($errors));
                return S::sample($t, count($errors) + 10);
            };
            $typedFallback = static function (string $failure) use ($seen, $t): int|string {
                $seen->add($failure);
                return S::sample($t, strlen($failure) + 10);
            };
            S::expectThat($ac, S::ok($value)->valueOrElse($fallback) === $value);
            S::expectThat($ac, S::failed()->valueOrElse($fallback) === S::sample($t, 11));
            S::expectThat($ac, S::typedOk($value)->valueOrElse($typedFallback) === $value);
            S::expectThat($ac, S::typedFailed('ee')->valueOrElse($typedFallback) === S::sample($t, 12));
            S::expectThat($ac, $seen->items === [1, 'ee']);
        }
    }
}
