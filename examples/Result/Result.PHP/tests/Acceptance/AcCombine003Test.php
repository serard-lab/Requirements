<?php

declare(strict_types=1);

namespace Result\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\Requirements\Ids;
use Result\Result;
use Result\Tests\Samples as S;
use Result\Tests\Seen;
use Result\ValidatedResult;

final class AcCombine003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_COMBINE_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_COMBINE_003;
        $merged = Result::combine2(S::failed(1), S::failed(2));
        $expected = [S::error(1), S::error(2)];
        S::expectThat($ac, $merged->map(static fn(array $pair): int|string => $pair[0])->validationResults() == $expected);
        $bound = $merged->bind(static fn(array $pair): ValidatedResult => ValidatedResult::success($pair[0]));
        S::expectThat($ac, $bound->validationResults() == $expected);
        $seen = new Seen();
        $recovery = static function (array $errors) use ($seen): array {
            $seen->add($errors);
            return [0, ''];
        };
        $merged->recover($recovery);
        $merged->tapError($seen->add(...));
        $merged->valueOrElse($recovery);
        S::expectThat($ac, $seen->items == [$expected, $expected, $expected]);
    }
}
