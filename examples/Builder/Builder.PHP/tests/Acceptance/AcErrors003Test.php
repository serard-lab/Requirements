<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\MemberName;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\Samples as S;
use Builder\ValidationResult;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcErrors003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_ERRORS_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_ERRORS_003;
        // C#'s ArgumentNullException is PHP's TypeError, which the types of the parameters raise.
        $validation = new ValidationResult();
        $name = new MemberName('name', Item::class);
        $calls = [
            static fn() => $validation->addError($name, null), // @phpstan-ignore argument.type (null on purpose)
            static fn() => $validation->addErrors($name, null), // @phpstan-ignore argument.type (null on purpose)
            static fn() => $validation->addErrorPairs(null), // @phpstan-ignore argument.type (null on purpose)
        ];
        foreach ($calls as $call) {
            S::expectThat($ac, S::thrown($call) instanceof \TypeError);
        }
        S::expectThat($ac, $validation->isSuccess());
    }
}
