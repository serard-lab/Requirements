<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\OrderPlaced;
use Saga\RequestPayment;
use Saga\Requirements\Ids;
use Saga\ReserveStock;
use Saga\StockReserved;
use Saga\Tests\Samples as S;

final class AcRes003Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_RES_003->value)]
    public function check(): void
    {
        $ac = Ids::AC_RES_003;
        foreach (S::SCOPES as $retry) {
            $saga = S::create($retry);
            S::expectThat($ac, $saga->handle(new OrderPlaced(S::ORDER, 'E1')) == new ReserveStock(S::ORDER));
            S::expectThat($ac, $saga->handle(new StockReserved('O99', 'E2')) === null);
            S::expectThat($ac, $saga->handle(new StockReserved(S::ORDER, 'E3')) == new RequestPayment(S::ORDER, 1));
            S::expectThat($ac, $saga->handle(new StockReserved(S::ORDER, 'E4')) === null);
        }
    }
}
