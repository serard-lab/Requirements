<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\OrderPlaced;
use Saga\RequestPayment;
use Saga\Requirements\Ids;
use Saga\StockReserved;
use Saga\Tests\Samples as S;

final class AcRes002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_RES_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_RES_002;
        foreach (S::SCOPES as $retry) {
            $saga = S::create($retry);
            $saga->handle(new OrderPlaced(S::ORDER, 'E1'));
            $reserved = new StockReserved(S::ORDER, 'E2');
            S::expectThat($ac, $saga->handle($reserved) == new RequestPayment(S::ORDER, 1));
            S::expectThat($ac, $saga->handle($reserved) === null);
        }
    }
}
