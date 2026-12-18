<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\IResult;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\Samples as S;
use Result\TypedResult;
use Result\ValidatedResult;

final class AcState001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_STATE_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_STATE_001;
        foreach (S::pairs() as [$t, $e]) {
            $results = [
                Result::success(),
                Result::failure(),
                ValidatedResult::success(S::sample($t)),
                ValidatedResult::failure(S::error()),
                TypedResult::success(S::sample($t)),
                TypedResult::failure(S::sample($e)),
            ];
            $states = array_map(static fn(IResult $result): bool => $result->isSuccess(), $results);
            S::expectThat($ac, $states === [true, false, true, false, true, false]);
            foreach ($results as $result) {
                S::expectThat($ac, $result->isFailure() === !$result->isSuccess());
            }
        }
    }
}
