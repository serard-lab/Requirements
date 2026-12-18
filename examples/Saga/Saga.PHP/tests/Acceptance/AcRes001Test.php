<?php

declare(strict_types=1);

namespace Saga\Tests\Acceptance;

use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;
use Saga\OrderPlaced;
use Saga\Requirements\Ids;
use Saga\ReserveStock;
use Saga\Tests\Samples as S;

final class AcRes001Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_RES_001->value)]
    public function check(): void
    {
        $ac = Ids::AC_RES_001;
        foreach (S::SCOPES as $retry) {
            $saga = S::create($retry);
            $placed = new OrderPlaced(S::ORDER, 'E1');
            S::expectThat($ac, $saga->handle($placed) == new ReserveStock(S::ORDER));
            S::expectThat($ac, $saga->handle($placed) === null);
        }
    }
}
