<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\Samples as S;
use Result\ValidatedResult;

final class AcCombine001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_COMBINE_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_COMBINE_001;
        $s = static fn(int $value): ValidatedResult => ValidatedResult::success($value);
        $pair = Result::combine2($s(1), ValidatedResult::success('two'));
        S::expectThat($ac, $pair->isSuccess() && $pair->value() === [1, 'two']);
        S::expectThat($ac, Result::combine3($s(1), $s(2), $s(3))->value() === [1, 2, 3]);
        S::expectThat($ac, Result::combine4($s(1), $s(2), $s(3), $s(4))->value() === [1, 2, 3, 4]);
        S::expectThat($ac, Result::combine5($s(1), $s(2), $s(3), $s(4), $s(5))->value() === [1, 2, 3, 4, 5]);
        $six = Result::combine6($s(1), $s(2), $s(3), $s(4), $s(5), $s(6));
        S::expectThat($ac, $six->value() === [1, 2, 3, 4, 5, 6]);
        $seven = Result::combine7($s(1), $s(2), $s(3), $s(4), $s(5), $s(6), $s(7));
        S::expectThat($ac, $seven->value() === [1, 2, 3, 4, 5, 6, 7]);
    }
}
