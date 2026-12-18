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

final class AcCombine002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_COMBINE_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_COMBINE_002;
        // Every pattern of failures for each arity: the errors are those of the failed inputs, in the order of the inputs.
        $combiners = [
            2 => Result::combine2(...),
            3 => Result::combine3(...),
            4 => Result::combine4(...),
            5 => Result::combine5(...),
            6 => Result::combine6(...),
            7 => Result::combine7(...),
        ];
        foreach ($combiners as $arity => $combine) {
            for ($pattern = 1; $pattern < (1 << $arity); $pattern++) {
                $inputs = [];
                $expected = [];
                for ($index = 0; $index < $arity; $index++) {
                    $failed = ($pattern & (1 << $index)) !== 0;
                    $inputs[] = $failed ? ValidatedResult::failure(S::error($index + 1)) : ValidatedResult::success($index);
                    if ($failed) {
                        $expected[] = S::error($index + 1);
                    }
                }
                S::expectThat($ac, $combine(...$inputs)->validationResults() == $expected);
            }
        }
        $first = Result::combine2(S::failed(1), S::failed(2));
        S::expectThat($ac, $first->isFailure() && $first->validationResult() == S::error(1));
    }
}
