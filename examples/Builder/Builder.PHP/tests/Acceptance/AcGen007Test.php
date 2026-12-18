<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Samples as S;
use Builder\Tests\Targets\MoneyBuilder;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcGen007Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_GEN_007->value)]
    public function check(): void
    {
        $ac = Ids::AC_GEN_007;
        $money = new MoneyBuilder()->withAmount(9)->withCurrency('EUR')->buildAsync()->await()->valueOrThrow()->resolved();
        S::expectThat($ac, $money->amount === 9 && $money->currency === 'EUR' && $money->madeByFactory);
    }
}
