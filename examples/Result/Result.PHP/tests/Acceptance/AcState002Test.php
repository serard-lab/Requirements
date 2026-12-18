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

final class AcState002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_STATE_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_STATE_002;
        foreach (S::KINDS as $t) {
            $value = S::sample($t);
            $validated = ValidatedResult::success($value);
            S::expectThat($ac, $validated->isSuccess() && $validated->value() === $value);
            S::expectThat($ac, $validated->validationResults() === [] && $validated->validationResult() === null);
            $typed = TypedResult::success($value);
            S::expectThat($ac, $typed->isSuccess() && $typed->value() === $value);
        }
    }
}
