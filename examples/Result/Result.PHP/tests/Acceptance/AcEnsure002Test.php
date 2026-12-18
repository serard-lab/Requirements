<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Tests\Samples as S;
use Result\ValidationError;

final class AcEnsure002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_ENSURE_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_ENSURE_002;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            $success = S::ok($value);
            $rejected = $success->ensure(static fn(): bool => false, static fn(): ValidationError => S::error(9));
            S::expectThat($ac, $rejected->isFailure() && $rejected->validationResults() == [S::error(9)]);
            $computed = $success->ensureFromValue(
                static fn(): bool => false,
                static fn(int|string $v): ValidationError => new ValidationError("rejected {$v}", ['Value']),
            );
            $expected = [new ValidationError("rejected {$value}", ['Value'])];
            S::expectThat($ac, $computed->isFailure() && $computed->validationResults() == $expected);
        }
    }
}
