<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\StrictProductBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen004Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_004->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_004;
        $built = new StrictProductBuilder()->withPrice(-1)->buildAsync()->await();
        S::expectThat($ac, $built->isFailure());
        S::expectThat($ac, S::same(S::messages($built->validationResult()), 'Name is required.', 'Price is negative.', 'Prices start at 0.'));
        // A member is named by the generated builder, whatever subclass validates it.
        S::expectThat($ac, S::same(S::members($built->validationResult()), 'ProductBuilder.name', 'ProductBuilder.price'));
        S::expectThat($ac, new StrictProductBuilder()->withName('Pen')->withPrice(0)->buildAsync()->await()->isSuccess());
    }
}
