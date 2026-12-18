<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\MemberName;
use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\InvalidOperation;
use Builder\Tests\TypedProbeBuilder;
use Builder\ValidationResult;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Result\ValidatedResult;

final class AcTyped003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_TYPED_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_TYPED_003;
        $validation = new ValidationResult();
        $validation->addError(new MemberName('name', Item::class), new \Exception('invalid'));
        $exception = new TypedProbeBuilder()->untypedException(ValidatedResult::success($validation));
        S::expectThat($ac, $exception instanceof InvalidOperation && $exception->getMessage() === 'invalid');
    }
}
