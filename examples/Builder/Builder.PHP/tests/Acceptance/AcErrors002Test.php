<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\MemberName;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\InvalidOperation;
use Builder\ValidationResult;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcErrors002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_ERRORS_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_ERRORS_002;
        $name = new MemberName('name', Item::class);
        $size = new MemberName('size', Item::class);
        $validation = new ValidationResult();
        $validation->addError($name, new \Exception('a'));
        // addErrors skips the null items of a list.
        $validation->addErrors($name, [new \Exception('b'), null, new InvalidOperation('c')]);
        S::expectThat($ac, !$validation->isSuccess());
        $one = $validation->toValidationError();
        S::expectThat($ac, $one->errorMessage === 'a; b; c' && $one->memberNames === ['Item.name']);

        $validation->addErrorPairs([[$size, new \Exception('d')], [$name, new \Exception('e')]]);
        $both = $validation->toValidationError();
        S::expectThat($ac, S::same(S::messages($both), 'a', 'b', 'c', 'd', 'e'));
        S::expectThat($ac, S::same(S::members($both), 'Item.name', 'Item.size'));
        // Each member keeps its messages in order.
        S::expectThat($ac, str_contains($both->errorMessage ?? '', 'a; b; c; e'));
    }
}
